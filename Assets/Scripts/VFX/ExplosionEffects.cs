using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Efek visual ledakan bom (hanya visual; damage tetap di Explosion/Bomb).
/// Mendengarkan <see cref="Bomb.Exploded"/>: efek pusat di petak bom, efek petak menjalar keluar dengan jeda
/// <see cref="tileDelay"/> per petak (hanya petak yang benar-benar terkena, jadi tidak menembus tembok),
/// serpihan peti di bata yang hancur, kilatan point light, dan getaran kamera. Semua efek memakai object pool.
/// </summary>
public class ExplosionEffects : MonoBehaviour
{
    [Header("Prefabs (Assets/Prefabs/VFX)")]
    public PooledEffect centerPrefab;
    public PooledEffect tilePrefab;
    public PooledEffect crateDebrisPrefab;

    [Header("Timing")]
    [Tooltip("Jeda antar petak saat api menjalar dari pusat (detik).")]
    [Min(0f)] public float tileDelay = 0.03f;
    [Tooltip("Api & asap terus menyala selama api ledakan masih berbahaya (Bomb.flameDuration), lalu berhenti tepat saat damage selesai.")]
    public bool matchFlameDuration = true;
    [Tooltip("Lama api menyala jika matchFlameDuration mati (detik).")]
    [Min(0f)] public float fireDuration = 0.6f;
    [Tooltip("Kecepatan hilangnya sisa partikel setelah durasi selesai (1 = normal, 4 = 4x lebih cepat).")]
    [Range(1f, 10f)] public float fadeOutSpeed = 4f;

    [Header("Size")]
    [Min(0.05f)] public float centerSize = 1f;
    [Min(0.05f)] public float tileSize = 1f;
    [Min(0.05f)] public float debrisSize = 1f;

    [Header("Flash light")]
    public bool flashLight = true;
    public Color lightColor = new Color(1f, 0.62f, 0.28f);
    [Min(0f)] public float lightIntensity = 8f;
    [Min(0.1f)] public float lightRange = 4.5f;
    [Min(0.01f)] public float lightDuration = 0.25f;

    [Header("Camera shake")]
    [Tooltip("Kosong = dicari di Main Camera.")]
    public CameraShake cameraShake;
    [Tooltip("Trauma yang ditambahkan tiap bom meledak (0..1). Kekuatan & durasi getaran diatur di CameraShake.")]
    [Range(0f, 1f)] public float shakePerExplosion = 0.45f;

    [Header("Pool")]
    [Min(0)] public int prewarmCenter = 4;
    [Min(0)] public int prewarmTile = 24;
    [Min(0)] public int prewarmDebris = 8;

    struct Pending
    {
        public float Time;
        public PooledEffect Prefab;
        public Vector3 Position;
        public float Size;
        public float Hold;
    }

    readonly Dictionary<PooledEffect, Stack<PooledEffect>> pools = new Dictionary<PooledEffect, Stack<PooledEffect>>();
    readonly Dictionary<PooledEffect, PooledEffect> sourceOf = new Dictionary<PooledEffect, PooledEffect>();
    readonly List<Pending> pending = new List<Pending>();
    Transform poolRoot;

    void OnEnable() => Bomb.Exploded += OnBombExploded;
    void OnDisable() => Bomb.Exploded -= OnBombExploded;

    void Start()
    {
        if (cameraShake == null && Camera.main != null) cameraShake = Camera.main.GetComponent<CameraShake>();
        Prewarm(centerPrefab, prewarmCenter);
        Prewarm(tilePrefab, prewarmTile);
        Prewarm(crateDebrisPrefab, prewarmDebris);
    }

    void OnBombExploded(Bomb bomb, ArenaGenerator arena, IReadOnlyList<Bomb.BlastCell> cells)
    {
        float now = Time.time;
        float duration = matchFlameDuration ? bomb.flameDuration : fireDuration;
        for (int i = 0; i < cells.Count; i++)
        {
            var c = cells[i];
            Vector3 pos = arena.GridToWorld(c.Cell);
            if (c.Step == 0)
            {
                var center = Spawn(centerPrefab, pos, centerSize, duration);
                if (center != null && flashLight && center.Flash != null)
                    center.Flash.Play(lightColor, lightIntensity, lightRange, lightDuration);
            }
            else
            {
                // Mulai lebih lambat tetapi berhenti bersamaan dengan damage api.
                float delay = c.Step * tileDelay;
                pending.Add(new Pending { Time = now + delay, Prefab = tilePrefab, Position = pos, Size = tileSize,
                                          Hold = Mathf.Max(0f, duration - delay) });
            }

            // Bata sudah hilang di frame ini (logika), jadi serpihan langsung muncul menggantikannya.
            if (c.Brick) Spawn(c.Debris != null ? c.Debris : crateDebrisPrefab, pos, debrisSize, 0f, 1f);
        }

        if (cameraShake != null) cameraShake.AddShake(shakePerExplosion);
    }

    void Update()
    {
        float now = Time.time;
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (pending[i].Time > now) continue;
            var p = pending[i];
            pending[i] = pending[pending.Count - 1];
            pending.RemoveAt(pending.Count - 1);
            Spawn(p.Prefab, p.Position, p.Size, p.Hold);
        }
    }

    PooledEffect Spawn(PooledEffect prefab, Vector3 position, float size, float hold) => Spawn(prefab, position, size, hold, fadeOutSpeed);

    PooledEffect Spawn(PooledEffect prefab, Vector3 position, float size, float hold, float fadeSpeed)
    {
        if (prefab == null) return null;
        var fx = Get(prefab);
        var t = fx.transform;
        t.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        t.localScale = Vector3.one * size;
        fx.gameObject.SetActive(true);
        fx.Play(hold, fadeSpeed);
        return fx;
    }

    PooledEffect Get(PooledEffect prefab)
    {
        if (pools.TryGetValue(prefab, out var stack) && stack.Count > 0) return stack.Pop();
        return Create(prefab);
    }

    PooledEffect Create(PooledEffect prefab)
    {
        if (poolRoot == null)
        {
            poolRoot = new GameObject("Pool").transform;
            poolRoot.SetParent(transform, false);
        }
        var fx = Instantiate(prefab, poolRoot);
        fx.name = prefab.name;
        fx.gameObject.SetActive(false);
        fx.SetRelease(Release);
        sourceOf[fx] = prefab;
        return fx;
    }

    void Release(PooledEffect fx)
    {
        fx.gameObject.SetActive(false);
        if (!sourceOf.TryGetValue(fx, out var prefab)) { Destroy(fx.gameObject); return; }
        if (!pools.TryGetValue(prefab, out var stack)) pools[prefab] = stack = new Stack<PooledEffect>();
        stack.Push(fx);
    }

    void Prewarm(PooledEffect prefab, int count)
    {
        if (prefab == null) return;
        for (int i = 0; i < count; i++) Release(Create(prefab));
    }
}
