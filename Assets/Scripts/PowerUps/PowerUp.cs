using System.Collections.Generic;
using UnityEngine;

public enum PowerUpType
{
    ExtraBomb,   // +1 bom aktif maksimum
    BlastRange,  // +1 jangkauan ledakan
    SpeedBoost,  // lebih cepat selama beberapa detik (animasi Running Fast)
}

/// <summary>
/// Item power-up di satu petak. Diambil oleh karakter yang punya PowerUpReceiver saat berada di petak ini.
/// Bisa dihancurkan api, kecuali selama spawnProtection setelah muncul.
/// </summary>
public class PowerUp : MonoBehaviour
{
    static readonly List<PowerUp> Active = new List<PowerUp>();

    public PowerUpType type;

    [Header("Visual")]
    [Tooltip("Bagian yang berputar & naik-turun. Kosong = tidak dianimasikan.")]
    public Transform visual;
    [Tooltip("Derajat per detik.")]
    public float spinSpeed = 90f;
    [Min(0f)] public float bobHeight = 0.08f;
    [Min(0f)] public float bobSpeed = 3f;

    [Header("Rules")]
    [Tooltip("Lama kebal terhadap api setelah muncul (detik), supaya tidak ikut hancur oleh ledakan yang membuka batanya.")]
    [Min(0f)] public float spawnProtection = 1f;

    ArenaGenerator arena;
    Vector2Int cell;
    Vector3 visualBasePos;
    float age;
    bool initialized;

    public Vector2Int Cell => cell;
    public bool CanBeDestroyed => age >= spawnProtection;

    public static PowerUp FindAt(Vector2Int c)
    {
        foreach (var p in Active)
            if (p != null && p.initialized && p.cell == c) return p;
        return null;
    }

    void Awake()
    {
        if (visual != null) visualBasePos = visual.localPosition;
    }

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    public void Init(ArenaGenerator arena, Vector2Int cell)
    {
        this.arena = arena;
        this.cell = cell;
        transform.position = arena.GridToWorld(cell);
        initialized = true;
    }

    void Start()
    {
        // Power-up yang ditaruh manual di scene: cari arena & petak sendiri.
        if (initialized) return;
        var a = FindAnyObjectByType<ArenaGenerator>();
        if (a != null) Init(a, a.WorldToGrid(transform.position));
    }

    void Update()
    {
        age += Time.deltaTime;
        if (visual != null)
        {
            visual.localRotation = Quaternion.Euler(0f, age * spinSpeed, 0f);
            visual.localPosition = visualBasePos + Vector3.up * (Mathf.Sin(age * bobSpeed) * bobHeight);
        }
        if (!initialized) return;

        foreach (var h in CharacterHealth.All)
        {
            if (h == null || !h.IsAlive || h.CurrentCell != cell) continue;
            var receiver = h.GetComponent<PowerUpReceiver>();
            if (receiver == null) continue;   // mis. musuh: tidak mengambil power-up
            receiver.Apply(type);
            Destroy(gameObject);
            return;
        }
    }

    public void DestroyByExplosion()
    {
        if (CanBeDestroyed) Destroy(gameObject);
    }
}
