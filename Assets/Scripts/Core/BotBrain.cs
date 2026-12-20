using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// AI bot. Urutan prioritas di setiap petak: kabur dari ledakan, taruh bom,
/// ambil power-up, lalu dekati sasaran. Pencarian jalur memakai BFS.
/// </summary>
[RequireComponent(typeof(GridMover), typeof(BombPlacer), typeof(Character))]
public class BotBrain : MonoBehaviour
{
    public int powerUpSearchRange = 6;
    public int escapeSearchRange = 10;
    public float flameDuration = 0.5f; // sama dengan Flame.lifetime
    public float safetyMargin = 0.25f; // cadangan waktu (detik)

    const float Never = float.MaxValue;
    static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    GridMover mover;
    BombPlacer placer;
    Character self;

    void Awake()
    {
        mover = GetComponent<GridMover>();
        placer = GetComponent<BombPlacer>();
        self = GetComponent<Character>();
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;
        if (mover.IsMoving) return;

        Vector2Int here = mover.GridPos;
        float[,] blastTime = BuildBlastTimeMap();

        // 1. Petak ini akan meledak: lari ke petak aman terdekat.
        if (blastTime[here.x, here.y] != Never)
        {
            Step(FindFirstStep(here, p => blastTime[p.x, p.y] == Never, blastTime, true, escapeSearchRange));
            return;
        }

        // 2. Ada sasaran: taruh bom, asalkan masih bisa kabur.
        bool hasTarget = HasTargetInRange(here);
        if (hasTarget && placer.CanPlace && CanEscapeAfterBomb(here, blastTime))
        {
            placer.Place();
            return;
        }
        if (hasTarget && !placer.CanPlace) return; // sudah di posisi bagus, tunggu bom kembali

        // 3. Ambil power-up yang dekat.
        var step = FindFirstStep(here, p => PowerUp.At(p) != null, blastTime, false, powerUpSearchRange);
        if (step.HasValue) { Step(step); return; }

        // 4. Dekati peti atau lawan.
        Step(FindFirstStep(here, HasTargetInRange, blastTime, false, 99));
    }

    void Step(Vector2Int? dir)
    {
        if (dir.HasValue) mover.TryMove(dir.Value);
    }

    /// <summary>Untuk setiap petak: berapa detik lagi terkena api (Never = aman).</summary>
    float[,] BuildBlastTimeMap()
    {
        var arena = ArenaGenerator.Instance;
        var map = new float[arena.width, arena.height];
        for (int x = 0; x < arena.width; x++)
            for (int y = 0; y < arena.height; y++)
                map[x, y] = Never;

        // Ledakan berantai: bom yang terkena api bom lain ikut meledak lebih awal.
        // Diulang sampai tidak ada waktu yang berubah.
        var explodeAt = new Dictionary<Bomb, float>();
        foreach (var b in Bomb.All) explodeAt[b] = b.TimeLeft;
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var b in Bomb.All)
                foreach (var p in Bomb.GetBlastTiles(b.GridPos, b.range))
                {
                    var other = Bomb.At(p);
                    if (other != null && other != b && explodeAt[b] < explodeAt[other])
                    {
                        explodeAt[other] = explodeAt[b];
                        changed = true;
                    }
                }
        }

        foreach (var b in Bomb.All)
            foreach (var p in Bomb.GetBlastTiles(b.GridPos, b.range))
                map[p.x, p.y] = Mathf.Min(map[p.x, p.y], explodeAt[b]);

        foreach (var f in Flame.All)
            map[f.GridPos.x, f.GridPos.y] = 0f;
        return map;
    }

    /// <summary>Aman jika bot pergi sebelum petak meledak, atau tiba setelah apinya padam.</summary>
    bool SafeAt(float blastAt, int step)
    {
        if (blastAt == Never) return true;
        float arrive = step / mover.moveSpeed;
        float leave = (step + 1) / mover.moveSpeed;
        bool passBefore = leave + safetyMargin < blastAt;
        bool arriveAfter = arrive > blastAt + flameDuration + safetyMargin;
        return passBefore || arriveAfter;
    }

    bool HasTargetInRange(Vector2Int p)
    {
        var arena = ArenaGenerator.Instance;
        foreach (var t in Bomb.GetBlastTiles(p, placer.fireRange))
        {
            if (arena.GetTile(t.x, t.y) == ArenaGenerator.Tile.Crate) return true;
            foreach (var c in GameManager.Instance.characters)
                if (c != self && c.IsAlive && ArenaGenerator.WorldToGrid(c.transform.position) == t)
                    return true;
        }
        return false;
    }

    /// <summary>Simulasi bom di petak ini, supaya bot tidak terjebak ledakannya sendiri.</summary>
    bool CanEscapeAfterBomb(Vector2Int here, float[,] blastTime)
    {
        var future = (float[,])blastTime.Clone();
        float fuse = placer.bombPrefab.GetComponent<Bomb>().fuseTime;
        foreach (var p in Bomb.GetBlastTiles(here, placer.fireRange))
        {
            future[p.x, p.y] = Mathf.Min(future[p.x, p.y], fuse);
            var other = Bomb.At(p);
            if (other != null)
                foreach (var q in Bomb.GetBlastTiles(other.GridPos, other.range))
                    future[q.x, q.y] = Mathf.Min(future[q.x, q.y], fuse);
        }
        return FindFirstStep(here, p => future[p.x, p.y] == Never, future, true, escapeSearchRange).HasValue;
    }

    /// <summary>
    /// BFS: arah langkah pertama menuju petak terdekat yang memenuhi isGoal, atau null.
    /// Jika escaping, petak yang akan meledak boleh dilewati asal sempat (lihat SafeAt).
    /// </summary>
    Vector2Int? FindFirstStep(Vector2Int start, System.Func<Vector2Int, bool> isGoal,
                              float[,] blastTime, bool escaping, int maxDepth)
    {
        var arena = ArenaGenerator.Instance;
        var cameFrom = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
        var depth = new Dictionary<Vector2Int, int> { [start] = 0 };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();

            if (current != start && isGoal(current))
            {
                Vector2Int p = current;
                while (cameFrom[p] != start) p = cameFrom[p];
                return p - start;
            }
            if (depth[current] >= maxDepth) continue;

            foreach (var dir in Shuffled())
            {
                Vector2Int next = current + dir;
                int step = depth[current] + 1;
                if (cameFrom.ContainsKey(next)) continue;
                if (!arena.IsWalkable(next.x, next.y)) continue;
                if (Bomb.At(next) != null) continue;
                if (Flame.At(next)) continue;

                float blastAt = blastTime[next.x, next.y];
                if (!escaping && blastAt != Never) continue;
                if (escaping && !SafeAt(blastAt, step)) continue;

                cameFrom[next] = current;
                depth[next] = step;
                queue.Enqueue(next);
            }
        }
        return null;
    }

    static Vector2Int[] Shuffled()
    {
        var dirs = (Vector2Int[])Directions.Clone();
        for (int i = dirs.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (dirs[i], dirs[j]) = (dirs[j], dirs[i]);
        }
        return dirs;
    }
}
