using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bom di tengah satu petak. Memblokir petak selama aktif, berdenyut, lalu meledak ke 4 arah.
/// Ledakan berhenti di tembok, menghancurkan bata pertama, dan memicu bom lain (rantai).
/// Jangkauan & waktu ledak diberikan oleh BombPlacer saat bom ditaruh.
/// </summary>
public class Bomb : MonoBehaviour
{
    static readonly List<Bomb> Active = new List<Bomb>();
    static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    /// <summary>Satu petak yang benar-benar terkena ledakan (untuk efek visual).</summary>
    public struct BlastCell
    {
        public Vector2Int Cell;
        /// <summary>Jarak dari pusat dalam petak (0 = petak bom).</summary>
        public int Step;
        /// <summary>Petak ini berisi bata yang dihancurkan ledakan ini.</summary>
        public bool Brick;
        /// <summary>Serpihan khusus obstacle yang hancur (null = serpihan bawaan).</summary>
        public PooledEffect Debris;
    }

    /// <summary>
    /// Dipanggil sekali setiap bom meledak, setelah api & kerusakan diproses. Hanya untuk efek visual/suara;
    /// daftar petak dipakai ulang, jangan disimpan.
    /// </summary>
    public static event Action<Bomb, ArenaGenerator, IReadOnlyList<BlastCell>> Exploded;
    static readonly List<BlastCell> BlastBuffer = new List<BlastCell>();

    [Header("Visual")]
    [Tooltip("Objek yang dianimasikan (muncul & berdenyut). Kosong = objek ini.")]
    public Transform visual;
    [Tooltip("Lama efek muncul membesar (detik).")]
    [Min(0.01f)] public float appearDuration = 0.2f;
    [Tooltip("Besar denyut relatif terhadap ukuran normal.")]
    [Range(0f, 0.5f)] public float pulseAmount = 0.08f;
    [Tooltip("Kecepatan denyut di awal (rad/detik).")]
    [Min(0f)] public float pulseSpeed = 6f;
    [Tooltip("Kecepatan denyut menjelang meledak (rad/detik).")]
    [Min(0f)] public float pulseSpeedNearEnd = 18f;

    [Header("Explosion")]
    public Explosion flamePrefab;
    [Tooltip("Lama api bertahan & mematikan (detik).")]
    [Min(0.05f)] public float flameDuration = 0.6f;
    [Tooltip("Jeda sebelum bom lain yang terkena ikut meledak (detik).")]
    [Min(0f)] public float chainDelay = 0.1f;

    ArenaGenerator arena;
    BombPlacer owner;
    Vector3 baseScale;
    float fuseTime, timer, age, pulsePhase;
    bool initialized, exploded;

    public Vector2Int Cell { get; private set; }
    public int Range { get; private set; }
    /// <summary>Sisa waktu sampai meledak (detik).</summary>
    public float TimeLeft => timer;
    public bool IsArmed => initialized && !exploded;
    public float FlameDuration => flameDuration;
    /// <summary>Semua bom yang sedang ada (dipakai AI untuk memperkirakan bahaya). Jangan diubah.</summary>
    public static IReadOnlyList<Bomb> All => Active;

    public static Bomb FindAt(Vector2Int cell)
    {
        foreach (var b in Active)
            if (b != null && b.initialized && !b.exploded && b.Cell == cell) return b;
        return null;
    }

    void Awake()
    {
        if (visual == null) visual = transform;
        baseScale = visual.localScale;
        visual.localScale = Vector3.zero;
    }

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    public void Init(ArenaGenerator arena, Vector2Int cell, int range, float fuseTime, BombPlacer owner)
    {
        this.arena = arena;
        this.owner = owner;
        Cell = cell;
        Range = range;
        this.fuseTime = Mathf.Max(0.01f, fuseTime);
        timer = this.fuseTime;
        arena.AddBlocker(cell);
        initialized = true;
    }

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Tooltip("Awal nama material badan bom (yang diwarnai sesuai pemilik).")]
    public string bodyMaterialPrefix = "Mt_bombs";

    /// <summary>Warnai badan bom (material berawalan bodyMaterialPrefix) tanpa mengubah material asli.</summary>
    public void SetBodyColor(Color color)
    {
        var block = new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].name.StartsWith(bodyMaterialPrefix)) continue;
                r.GetPropertyBlock(block, i);
                block.SetColor(BaseColorId, color);
                r.SetPropertyBlock(block, i);
            }
        }
    }

    /// <summary>Picu ledakan lebih cepat (rantai). Tidak memperlambat bom yang sudah hampir meledak.</summary>
    public void TriggerChain(float delay)
    {
        if (!exploded) timer = Mathf.Min(timer, delay);
    }

    void Update()
    {
        if (!initialized || exploded) return;

        age += Time.deltaTime;
        timer -= Time.deltaTime;
        AnimateVisual();

        if (timer <= 0f) Explode();
    }

    void AnimateVisual()
    {
        float s;
        if (age < appearDuration)
        {
            // Muncul membesar dengan sedikit "overshoot" (ease-out back).
            float t = age / appearDuration - 1f;
            const float c1 = 1.70158f, c3 = c1 + 1f;
            s = 1f + c3 * t * t * t + c1 * t * t;
        }
        else
        {
            float progress = 1f - Mathf.Clamp01(timer / fuseTime);
            pulsePhase += Mathf.Lerp(pulseSpeed, pulseSpeedNearEnd, progress) * Time.deltaTime;
            s = 1f + Mathf.Sin(pulsePhase) * pulseAmount;
        }
        visual.localScale = baseScale * s;
    }

    public void Explode()
    {
        if (!initialized || exploded) return;
        exploded = true;
        arena.RemoveBlocker(Cell);

        BlastBuffer.Clear();
        BlastBuffer.Add(new BlastCell { Cell = Cell, Step = 0 });
        SpawnFlame(Cell);
        foreach (var dir in Directions)
        {
            for (int i = 1; i <= Range; i++)
            {
                var c = Cell + dir * i;
                var type = arena.GetCell(c);
                if (type == CellType.Wall) break;          // tembok/pilar: api berhenti sebelum petak ini

                PooledEffect debris = null;
                if (type == CellType.Brick)
                {
                    var obj = arena.GetCellObject(c);
                    var info = obj != null ? obj.GetComponent<ObstacleDebris>() : null;
                    if (info != null) debris = info.debris;
                }
                BlastBuffer.Add(new BlastCell { Cell = c, Step = i, Brick = type == CellType.Brick, Debris = debris });
                SpawnFlame(c);
                if (type == CellType.Brick)                // bata pertama hancur, api berhenti
                {
                    arena.DestroyBrick(c);
                    break;
                }
                var other = FindAt(c);
                if (other != null)                         // bom lain ikut meledak
                {
                    other.TriggerChain(chainDelay);
                    break;
                }
            }
        }

        Exploded?.Invoke(this, arena, BlastBuffer);

        if (owner != null) owner.OnBombFinished(this);
        Destroy(gameObject);
    }

    void SpawnFlame(Vector2Int c)
    {
        if (flamePrefab == null) return;
        var flame = Instantiate(flamePrefab, arena.GridToWorld(c), Quaternion.identity);
        flame.Init(arena, c, flameDuration);
    }

    void OnDestroy()
    {
        // Bom dihapus tanpa meledak (mis. scene di-unload): lepaskan petak & kuota pemilik.
        if (!initialized || exploded) return;
        if (arena != null) arena.RemoveBlocker(Cell);
        if (owner != null) owner.OnBombFinished(this);
    }
}
