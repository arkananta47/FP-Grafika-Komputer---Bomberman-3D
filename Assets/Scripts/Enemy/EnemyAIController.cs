using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Otak lawan AI. Menggantikan PlayerInputController: memakai GridMover & BombPlacer yang sama dengan pemain.
///
/// Setiap kali sampai di tengah petak (atau saat diam, tiap <see cref="thinkDelay"/>), AI:
/// 1. Menghitung peta bahaya: petak mana yang akan terkena api dan kapan (semua bom, termasuk rantai, + api aktif).
/// 2. Jika petaknya berbahaya → lari ke petak aman terdekat yang bisa dicapai tanpa melewati api.
/// 3. Jika bom dari petak ini akan mengenai pemain / bata dan masih ada jalan kabur → taruh bom lalu kabur.
/// 4. Ambil power-up terdekat yang aman.
/// 5. Jalan ke "titik bom" terbaik (petak dari mana bom mengenai pemain atau bata), utamakan yang mengenai pemain.
/// Pencarian jalan memakai BFS di grid dengan perkiraan waktu tiba per petak, sehingga AI tidak melewati
/// petak tepat saat apinya menyala.
/// </summary>
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(GridMover))]
public class EnemyAIController : MonoBehaviour
{
    [Tooltip("Kosong = dicari otomatis.")]
    public ArenaGenerator arena;

    [Header("Difficulty")]
    [Tooltip("Jika aktif, memakai tingkat kesulitan dari MatchConfig (pilihan di Main Menu).")]
    public bool useMatchConfigDifficulty = true;
    public AIDifficulty difficulty = AIDifficulty.Medium;
    [HideInInspector] public bool forceAIOnly;
    [HideInInspector] public int slotIndex = 1;

    [Header("Perilaku")]
    [Tooltip("Jeda berpikir saat diam (detik). Makin besar makin lambat bereaksi.")]
    [Min(0f)] public float thinkDelay = 0.35f;
    [Tooltip("Jeda sebelum mulai bergerak di awal permainan (detik).")]
    [Min(0f)] public float startDelay = 2f;
    [Tooltip("Peluang menaruh bom saat pemain berada di jalur ledakan (0..1).")]
    [Range(0f, 1f)] public float aggression = 0.6f;
    [Tooltip("Peluang menaruh bom untuk menghancurkan bata (0..1). Kurang dari 1 = sesekali melewatkan.")]
    [Range(0f, 1f)] public float brickBombChance = 0.9f;
    [Tooltip("Seberapa kuat bot mengutamakan titik bom yang mengenai pemain (dalam petak jarak). Makin kecil makin jarang memburu.")]
    [Min(0f)] public float huntBonus = 3f;
    [Tooltip("Peluang bot ragu sejenak setiap sampai di petak (hanya saat aman). Membuat bot lebih manusiawi & mudah dilawan.")]
    [Range(0f, 1f)] public float hesitateChance = 0.15f;
    [Tooltip("Lama ragu (detik, min..maks).")]
    public Vector2 hesitateTime = new Vector2(0.3f, 0.7f);
    [Tooltip("Power-up lebih jauh dari ini (petak) diabaikan.")]
    [Min(1)] public int powerUpSearchDistance = 10;
    [Tooltip("Cadangan waktu (detik) terhadap api saat menilai aman/tidaknya petak.")]
    [Min(0f)] public float safetyMargin = 0.3f;
    [Tooltip("Lama api dianggap menyala bila tidak diketahui dari bom (detik).")]
    [Min(0.05f)] public float defaultFlameDuration = 0.6f;

    [Header("Taktik Lanjutan")]
    [Tooltip("Faktor acak saat memilih titik bom (makin besar makin sering memilih titik yang tidak optimal).")]
    [Min(0f)] public float spotNoise = 1f;
    [Tooltip("Jeda pemeriksaan bahaya baru saat sedang diam/ragu (detik). 0 = langsung bereaksi.")]
    [Min(0f)] public float dangerReactionDelay = 0f;
    [Tooltip("Hitung ledakan rantai antar bom dalam peta bahaya.")]
    public bool predictChainBombs = true;
    [Tooltip("Aktifkan taktik cerdas (pilih pelarian terbuka, hindari jalan buntu, prioritaskan bata beruntun & arah ke pemain).")]
    public bool smartTactics = false;
    [Tooltip("Bonus menjaga target yang sedang dituju agar tidak bolak-balik.")]
    [Min(0f)] public float goalCommitBonus = 0.8f;

    static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    GridMover mover;
    BombPlacer placer;
    CharacterHealth health;
    CharacterHealth player;

    readonly List<Vector2Int> path = new List<Vector2Int>();
    int pathIndex;
    Vector2Int travelDir;
    Vector2Int? currentGoal;
    float thinkTimer;
    float dangerCheckTimer;

    // Peta bahaya: petak → jendela waktu api (x = mulai, y = selesai), relatif ke sekarang.
    readonly Dictionary<Vector2Int, Vector2> danger = new Dictionary<Vector2Int, Vector2>();
    // Hasil BFS.
    readonly Dictionary<Vector2Int, int> depth = new Dictionary<Vector2Int, int>();
    readonly Dictionary<Vector2Int, Vector2Int> parent = new Dictionary<Vector2Int, Vector2Int>();
    readonly Queue<Vector2Int> queue = new Queue<Vector2Int>();

    struct BombInfo
    {
        public Vector2Int Cell;
        public int Range;
        public float Time;
        public float Flame;
    }
    readonly List<BombInfo> bombs = new List<BombInfo>();

    public string DifficultyLabel => difficulty switch
    {
        AIDifficulty.Easy => "EASY",
        AIDifficulty.Hard => "HARD",
        _ => "MED",
    };

    void Awake()
    {
        if (arena == null) arena = FindAnyObjectByType<ArenaGenerator>();
        mover = GetComponent<GridMover>();
        placer = GetComponent<BombPlacer>();
        health = GetComponent<CharacterHealth>();
        if (!enabled) return;

        if (MatchConfig.IsMultiplayer && !forceAIOnly)
        {
            if (mover != null) mover.moveSpeed = 3.5f;
            enabled = false;
            var p2Input = GetComponent<PlayerInputController>();
            if (p2Input == null) p2Input = gameObject.AddComponent<PlayerInputController>();
            p2Input.SetProfile(PlayerInputController.InputProfile.Player2);
            return;
        }

        if (useMatchConfigDifficulty) difficulty = MatchConfig.SelectedDifficulty;
        ApplyDifficulty(difficulty);
    }

    /// <summary>Menyesuaikan kecepatan dan parameter kecerdasan AI sesuai tingkat kesulitan.</summary>
    public void ApplyDifficulty(AIDifficulty level)
    {
        difficulty = level;
        switch (level)
        {
            case AIDifficulty.Easy:
                if (mover != null) mover.moveSpeed = 2.8f;
                thinkDelay = 0.55f;
                startDelay = 2.5f;
                aggression = 0.25f;
                brickBombChance = 0.6f;
                huntBonus = 1f;
                hesitateChance = 0.28f;
                hesitateTime = new Vector2(0.4f, 0.9f);
                powerUpSearchDistance = 4;
                safetyMargin = 0.18f;
                spotNoise = 3.5f;
                dangerReactionDelay = 0.28f;
                predictChainBombs = false;
                smartTactics = false;
                goalCommitBonus = 0f;
                break;

            case AIDifficulty.Hard:
                if (mover != null) mover.moveSpeed = 3.9f;
                thinkDelay = 0.08f;
                startDelay = 0.6f;
                aggression = 1f;
                brickBombChance = 1f;
                huntBonus = 7f;
                hesitateChance = 0f;
                hesitateTime = Vector2.zero;
                powerUpSearchDistance = 24;
                safetyMargin = 0.36f;
                spotNoise = 0.12f;
                dangerReactionDelay = 0f;
                predictChainBombs = true;
                smartTactics = true;
                goalCommitBonus = 1.6f;
                break;

            default: // Medium
                if (mover != null) mover.moveSpeed = 3.5f;
                thinkDelay = 0.28f;
                startDelay = 1.5f;
                aggression = 0.65f;
                brickBombChance = 0.9f;
                huntBonus = 3.5f;
                hesitateChance = 0.12f;
                hesitateTime = new Vector2(0.2f, 0.5f);
                powerUpSearchDistance = 10;
                safetyMargin = 0.3f;
                spotNoise = 1f;
                dangerReactionDelay = 0f;
                predictChainBombs = true;
                smartTactics = false;
                goalCommitBonus = 0.8f;
                break;
        }
    }

    void Start()
    {
        RefreshPrimaryTarget();
        thinkTimer = startDelay;
        dangerCheckTimer = dangerReactionDelay;
    }

    CharacterHealth RefreshPrimaryTarget()
    {
        CharacterHealth nearest = null;
        int bestDist = int.MaxValue;
        Vector2Int myCell = mover != null ? mover.CurrentCell : Vector2Int.zero;

        foreach (var h in CharacterHealth.All)
        {
            if (h == null || h == health || !h.IsAlive) continue;
            int d = Manhattan(myCell, h.CurrentCell);
            if (d < bestDist)
            {
                bestDist = d;
                nearest = h;
            }
        }
        player = nearest;
        return player;
    }

    void OnDisable()
    {
        path.Clear();
        currentGoal = null;
        if (mover != null) mover.Stop();
    }

    void Update()
    {
        if (GamePause.IsPaused || arena == null || (health != null && !health.IsAlive)) return;
        RefreshPrimaryTarget();
        if (player == null)
        {
            // Semua lawan sudah kalah: ronde selesai, bot berhenti di tempat.
            path.Clear();
            currentGoal = null;
            mover.Stop();
            return;
        }

        if (pathIndex < path.Count)
        {
            FollowPath();
            return;
        }

        mover.Stop();
        thinkTimer -= Time.deltaTime;
        dangerCheckTimer -= Time.deltaTime;
        // Saat menunggu/ragu tetap waspada; pada Easy ada jeda reaksi singkat.
        if (thinkTimer > 0f)
        {
            if (dangerCheckTimer > 0f) return;
            dangerCheckTimer = dangerReactionDelay;
            if (!InDangerNow()) return;
        }
        thinkTimer = thinkDelay;
        dangerCheckTimer = dangerReactionDelay;
        Think();
    }

    // ------------------------------------------------------------------ Gerak

    void FollowPath()
    {
        var next = path[pathIndex];
        if (!arena.IsPassable(next))
        {
            // Jalan tertutup (mis. bom baru): berhenti dan pikir ulang dari petak sekarang.
            path.Clear();
            Think();
            return;
        }

        Vector3 to = arena.GridToWorld(next) - transform.position;
        to.y = 0f;
        var dir3 = new Vector3(travelDir.x, 0f, travelDir.y);
        if (Vector3.Dot(to, dir3) <= 0.02f * arena.CellSize)
        {
            // Sampai di tengah petak berikutnya: pikir ulang (bahaya bisa berubah setiap saat).
            pathIndex++;
            if (hesitateChance > 0f && Random.value < hesitateChance && !InDangerNow())
            {
                path.Clear();
                mover.Stop();
                thinkTimer = Random.Range(hesitateTime.x, Mathf.Max(hesitateTime.x, hesitateTime.y));
                dangerCheckTimer = dangerReactionDelay;
                return;
            }
            Think();
            return;
        }
        mover.SetInput(travelDir);
    }

    void SetPath(List<Vector2Int> newPath, Vector2Int? goal = null)
    {
        path.Clear();
        pathIndex = 0;
        currentGoal = goal;
        if (newPath == null || newPath.Count == 0) { mover.Stop(); return; }
        path.AddRange(newPath);
        travelDir = path[0] - mover.CurrentCell;
        mover.SetInput(travelDir);
    }

    // ------------------------------------------------------------------ Keputusan

    void Think()
    {
        var cur = mover.CurrentCell;
        BuildDanger(null);

        // 1. Kabur kalau petak sekarang akan terkena api.
        if (danger.ContainsKey(cur))
        {
            Search(cur);
            var safe = BestCell(cur, c => IsSafeToStay(c), EscapeScore);
            if (!safe.HasValue && difficulty != AIDifficulty.Easy)
            {
                // Jika semua petak terancam, cari yang paling lambat meledak untuk mengulur waktu.
                safe = BestCell(cur, _ => true, (c, d) => -GetDangerStartTime(c) + d * 0.05f);
            }
            SetPath(PathTo(safe));
            return;
        }

        // 2. Taruh bom kalau bermanfaat dan masih bisa kabur.
        if (placer != null && placer.AvailableBombs > 0 && WantsToBomb(cur) && TryFindEscape(cur, out var escape))
        {
            if (placer.TryPlaceBomb())
            {
                SetPath(escape);
                return;
            }
        }

        Search(cur);

        // 3. Power-up terdekat yang aman.
        var powerUpCell = BestCell(cur, c => PowerUp.FindAt(c) != null && IsSafeToStay(c) && depth[c] <= powerUpSearchDistance,
                                   (c, d) => d - (currentGoal.HasValue && c == currentGoal.Value ? goalCommitBonus : 0f));
        if (powerUpCell.HasValue)
        {
            SetPath(PathTo(powerUpCell), powerUpCell);
            return;
        }

        // 4. Titik bom terbaik (hanya kalau masih punya bom; kalau tidak, tunggu di tempat aman).
        if (placer != null && placer.AvailableBombs > 0)
        {
            var playerCell = player != null && player.IsAlive ? player.CurrentCell : cur;
            var spot = BestCell(cur,
                c => c != cur
                     && IsSafeToStay(c)
                     && BlastValue(c, placer.bombRange, out _) > 0
                     && (!smartTactics || CanLikelyEscapeSpot(c, placer.bombRange)),
                (c, d) =>
                {
                    int val = BlastValue(c, placer.bombRange, out bool hitsPlayer);
                    float score = d - (hitsPlayer ? huntBonus : 0f) + Random.value * spotNoise;
                    if (currentGoal.HasValue && c == currentGoal.Value)
                        score -= goalCommitBonus;
                    if (smartTactics)
                    {
                        score -= val * 0.75f;
                        if (player != null && player.IsAlive)
                            score += Manhattan(c, playerCell) * 0.25f;
                    }
                    return score;
                });
            if (spot.HasValue)
            {
                SetPath(PathTo(spot), spot);
                return;
            }
        }

        // 5. Tidak ada tujuan: dekati pemain kalau ada jalannya.
        if (player != null && player.IsAlive)
        {
            var near = BestCell(cur, c => IsSafeToStay(c), (c, d) => Manhattan(c, player.CurrentCell) + d * 0.1f);
            if (near.HasValue && near.Value != cur)
            {
                SetPath(PathTo(near), near);
                return;
            }
        }
        SetPath(null);
    }

    bool InDangerNow()
    {
        BuildDanger(null);
        return danger.ContainsKey(mover.CurrentCell);
    }

    bool WantsToBomb(Vector2Int cur)
    {
        if (Bomb.FindAt(cur) != null) return false;
        int value = BlastValue(cur, placer.bombRange, out bool hitsPlayer);
        if (hitsPlayer && Random.value < aggression) return true;
        if (value > 0 && !hitsPlayer && Random.value < brickBombChance) return true;

        // Hard AI: bila punya cadangan bom >= 2 dan pemain terjepit di lorong dekat, taruh bom untuk memotong jalan.
        if (smartTactics && placer.AvailableBombs >= 2 && player != null && player.IsAlive)
        {
            var pc = player.CurrentCell;
            if (!danger.ContainsKey(pc)
                && Manhattan(cur, pc) <= placer.bombRange + 2
                && CountPassableNeighbors(pc) <= 2)
            {
                return true;
            }
        }
        return false;
    }

    float EscapeScore(Vector2Int c, int d)
    {
        if (!smartTactics) return d;
        return d - CountPassableNeighbors(c) * 0.45f;
    }

    float GetDangerStartTime(Vector2Int c) => danger.TryGetValue(c, out var w) ? w.x : 999f;

    int CountPassableNeighbors(Vector2Int c)
    {
        int count = 0;
        foreach (var d in Dirs)
            if (arena.IsPassable(c + d)) count++;
        return count;
    }

    /// <summary>Cek cepat apakah titik bom <paramref name="spot"/> tidak berupa jalan buntu sependek jangkauan ledakan.</summary>
    bool CanLikelyEscapeSpot(Vector2Int spot, int range)
    {
        foreach (var dir in Dirs)
        {
            var perp1 = new Vector2Int(dir.y, dir.x);
            var perp2 = -perp1;
            for (int i = 1; i <= range + 1; i++)
            {
                var p = spot + dir * i;
                if (!arena.IsPassable(p)) break;
                if (i > range) return true;
                if (arena.IsPassable(p + perp1) || arena.IsPassable(p + perp2)) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Jumlah sasaran yang terkena bom dari <paramref name="c"/>: bata pertama di tiap arah (+1) dan lawan hidup (+3).
    /// </summary>
    int BlastValue(Vector2Int c, int range, out bool hitsPlayer)
    {
        hitsPlayer = false;
        int value = 0;

        bool HasOpponentAt(Vector2Int cell)
        {
            foreach (var h in CharacterHealth.All)
                if (h != null && h != health && h.IsAlive && h.CurrentCell == cell)
                    return true;
            return false;
        }

        if (HasOpponentAt(c)) { hitsPlayer = true; value += 3; }
        foreach (var d in Dirs)
        {
            for (int i = 1; i <= range; i++)
            {
                var p = c + d * i;
                var type = arena.GetCell(p);
                if (type == CellType.Wall) break;
                if (type == CellType.Brick)
                {
                    value++;
                    break;
                }
                if (HasOpponentAt(p)) { hitsPlayer = true; value += 3; }
                if (Bomb.FindAt(p) != null) break;
            }
        }
        return value;
    }

    /// <summary>Simulasikan bom di petak sekarang; ada jalur ke petak aman sebelum meledak?</summary>
    bool TryFindEscape(Vector2Int cur, out List<Vector2Int> escape)
    {
        escape = null;
        BuildDanger(new BombInfo { Cell = cur, Range = placer.bombRange, Time = placer.fuseTime, Flame = defaultFlameDuration });
        Search(cur, blockStart: true);
        var target = BestCell(cur, c => c != cur && IsSafeToStay(c), EscapeScore);
        if (target.HasValue) escape = PathTo(target);
        BuildDanger(null); // kembalikan peta bahaya yang sebenarnya
        return escape != null;
    }

    // ------------------------------------------------------------------ Peta bahaya

    void BuildDanger(BombInfo? extra)
    {
        danger.Clear();
        bombs.Clear();
        foreach (var b in Bomb.All)
            if (b != null && b.IsArmed)
                bombs.Add(new BombInfo { Cell = b.Cell, Range = b.Range, Time = b.TimeLeft, Flame = b.FlameDuration });
        if (extra.HasValue) bombs.Add(extra.Value);

        // Rantai: bom yang terkena ledakan bom lain meledak paling lambat saat itu.
        if (predictChainBombs)
        {
            bool changed = true;
            for (int guard = 0; changed && guard < 16; guard++)
            {
                changed = false;
                for (int i = 0; i < bombs.Count; i++)
                for (int j = 0; j < bombs.Count; j++)
                {
                    if (i == j || bombs[j].Time <= bombs[i].Time) continue;
                    if (!BlastReaches(bombs[i], bombs[j].Cell)) continue;
                    var bj = bombs[j];
                    bj.Time = bombs[i].Time;
                    bombs[j] = bj;
                    changed = true;
                }
            }
        }

        foreach (var b in bombs)
        {
            Mark(b.Cell, b.Time, b.Time + b.Flame);
            foreach (var d in Dirs)
            {
                for (int i = 1; i <= b.Range; i++)
                {
                    var c = b.Cell + d * i;
                    var type = arena.GetCell(c);
                    if (type == CellType.Wall) break;
                    Mark(c, b.Time, b.Time + b.Flame);
                    if (type == CellType.Brick || IsBombCell(c)) break;
                }
            }
        }

        foreach (var e in Explosion.All)
            if (e != null) Mark(e.Cell, 0f, e.TimeLeft);

        if (arena != null && arena.HasShrinkWarning)
        {
            float warnTime = arena.ShrinkWarningTimeLeft;
            foreach (var c in arena.GetShrinkRingCells(arena.ShrinkLevel + 1))
                Mark(c, warnTime, 999f);
        }
    }

    bool BlastReaches(BombInfo b, Vector2Int target)
    {
        foreach (var d in Dirs)
        {
            for (int i = 1; i <= b.Range; i++)
            {
                var c = b.Cell + d * i;
                var type = arena.GetCell(c);
                if (type == CellType.Wall) break;
                if (c == target) return true;
                if (type == CellType.Brick || IsBombCell(c)) break;
            }
        }
        return false;
    }

    bool IsBombCell(Vector2Int c)
    {
        foreach (var b in bombs) if (b.Cell == c) return true;
        return false;
    }

    void Mark(Vector2Int c, float start, float end)
    {
        if (danger.TryGetValue(c, out var w)) danger[c] = new Vector2(Mathf.Min(w.x, start), Mathf.Max(w.y, end));
        else danger[c] = new Vector2(start, end);
    }

    // ------------------------------------------------------------------ Pencarian jalan

    float StepTime => 1f / Mathf.Max(0.1f, mover.CurrentSpeed);

    /// <summary>Aman berada di petak ini selama [t0, t1] (detik dari sekarang)?</summary>
    bool SafeDuring(Vector2Int c, float t0, float t1)
    {
        if (!danger.TryGetValue(c, out var w)) return true;
        return t1 < w.x - safetyMargin || t0 > w.y + safetyMargin;
    }

    /// <summary>Aman untuk berhenti dan menunggu di petak ini (tidak akan terkena api lagi setelah tiba).</summary>
    bool IsSafeToStay(Vector2Int c)
    {
        if (!depth.TryGetValue(c, out int d)) return false;
        if (!danger.TryGetValue(c, out var w)) return true;
        return d * StepTime > w.y + safetyMargin;
    }

    /// <summary>BFS dari <paramref name="start"/>: hanya lewat petak yang bisa dilewati dan aman saat dilalui.</summary>
    void Search(Vector2Int start, bool blockStart = false)
    {
        depth.Clear();
        parent.Clear();
        queue.Clear();
        depth[start] = 0;
        queue.Enqueue(start);
        float st = StepTime;
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            int d = depth[c];
            foreach (var dir in Dirs)
            {
                var n = c + dir;
                if (depth.ContainsKey(n) || !arena.IsPassable(n)) continue;
                if (blockStart && n == start) continue;
                int nd = d + 1;
                if (!SafeDuring(n, (nd - 0.5f) * st, (nd + 0.5f) * st)) continue;
                depth[n] = nd;
                parent[n] = c;
                queue.Enqueue(n);
            }
        }
    }

    /// <summary>Petak hasil BFS dengan skor terkecil yang memenuhi syarat.</summary>
    Vector2Int? BestCell(Vector2Int start, System.Func<Vector2Int, bool> accept, System.Func<Vector2Int, int, float> score)
    {
        Vector2Int? best = null;
        float bestScore = float.MaxValue;
        foreach (var kv in depth)
        {
            if (!accept(kv.Key)) continue;
            float s = score(kv.Key, kv.Value);
            if (s < bestScore) { bestScore = s; best = kv.Key; }
        }
        return best;
    }

    /// <summary>Jalur dari posisi sekarang ke target (tanpa petak awal). Null jika target kosong.</summary>
    List<Vector2Int> PathTo(Vector2Int? target)
    {
        if (!target.HasValue) return null;
        var list = new List<Vector2Int>();
        var c = target.Value;
        while (parent.TryGetValue(c, out var p))
        {
            list.Add(c);
            c = p;
        }
        list.Reverse();
        return list;
    }

    static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
}
