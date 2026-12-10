using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>Isi satu petak pada grid arena.</summary>
public enum CellType
{
    Empty = 0,
    Wall = 1,   // tembok luar + pilar (tidak bisa dihancurkan)
    Brick = 2,  // balok bata (bisa dihancurkan)
}

/// <summary>
/// Membangun arena Bomberman berbasis grid dan menyimpan data grid-nya
/// supaya bisa dipakai sistem lain (bom, musuh, spawn player).
///
/// Koordinat grid: x = 0..Width-1 (kiri ke kanan), y = 0..Height-1 (bawah ke atas, sumbu Z dunia).
/// Baris/kolom terluar adalah tembok permanen. Arena berpusat di posisi GameObject ini.
/// </summary>
[DefaultExecutionOrder(-100)] // grid harus siap sebelum script gerak/bom berjalan
public class ArenaGenerator : MonoBehaviour
{
    const string RootName = "GeneratedArena";

    [Header("Grid")]
    [Min(5)] public int width = 15;
    [Min(5)] public int height = 13;
    [Min(0.1f)] public float cellSize = 1f;

    [Header("Random")]
    [Range(0f, 1f)] public float brickChance = 0.7f;
    public int seed = 12345;
    [Tooltip("Jika aktif, seed diacak setiap kali generate saat Play.")]
    public bool randomizeSeedOnPlay = false;

    [Header("Prefabs")]
    public GameObject floorPrefab;
    public GameObject wallPrefab;
    public GameObject brickPrefab;

    [Header("Behaviour")]
    public bool generateOnStart = true;
    [Min(0.01f)] public float floorThickness = 0.2f;

    [Header("Visual")]
    [Tooltip("Skala visual balok bata (anak 'Visual' di prefab Brick). Collider & logika grid tetap 1 petak; alas tetap menempel di lantai.")]
    [Range(0.5f, 1f)] public float brickVisualScale = 0.85f;
    const string BrickVisualName = "Visual";

    // Data grid diratakan (index = y * width + x) supaya ikut diserialisasi di Edit mode.
    [SerializeField, HideInInspector] CellType[] cells;
    [SerializeField, HideInInspector] int gridWidth;
    [SerializeField, HideInInspector] int gridHeight;

    readonly Dictionary<Vector2Int, GameObject> cellObjects = new Dictionary<Vector2Int, GameObject>();
    // Penghalang dinamis di atas petak kosong (mis. bom). Nilai = jumlah penghalang di petak tsb.
    readonly Dictionary<Vector2Int, int> blockers = new Dictionary<Vector2Int, int>();

    public int Width => gridWidth;
    public int Height => gridHeight;
    public float CellSize => cellSize;

    /// <summary>Dipanggil setiap kali bata hancur (mis. untuk menjatuhkan power-up).</summary>
    public event System.Action<Vector2Int> BrickDestroyed;

    void Awake()
    {
        if (!generateOnStart) return;
        if (randomizeSeedOnPlay) seed = Random.Range(int.MinValue, int.MaxValue);
        Generate();
    }

    // ------------------------------------------------------------------ Generate

    [ContextMenu("Generate Arena")]
    public void Generate()
    {
        Clear();
        BuildGridData();
        SpawnObjects();
        MarkDirty();
    }

    [ContextMenu("Clear Arena")]
    public void Clear()
    {
        // Hapus semua container lama (bisa lebih dari satu kalau pernah terduplikasi).
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);
            if (child.name != RootName) continue;
            if (Application.isPlaying)
            {
                child.SetParent(null); // supaya tidak terhitung lagi sebelum Destroy selesai
                Destroy(child.gameObject);
            }
            else
            {
                DestroyImmediate(child.gameObject);
            }
        }
        cellObjects.Clear();
        blockers.Clear();
        MarkDirty();
    }

    void BuildGridData()
    {
        gridWidth = width;
        gridHeight = height;
        cells = new CellType[gridWidth * gridHeight];
        var rng = new System.Random(seed);
        var spawnCells = new HashSet<Vector2Int>(GetSpawnZoneCells());

        for (int y = 0; y < gridHeight; y++)
        for (int x = 0; x < gridWidth; x++)
        {
            var c = new Vector2Int(x, y);
            CellType type;
            if (IsBorder(c)) type = CellType.Wall;
            else if (spawnCells.Contains(c)) type = CellType.Empty;       // zona spawn selalu kosong
            else if (x % 2 == 0 && y % 2 == 0) type = CellType.Wall;      // pilar
            else type = rng.NextDouble() < brickChance ? CellType.Brick : CellType.Empty;
            cells[y * gridWidth + x] = type;
        }
    }

    void SpawnObjects()
    {
        var root = new GameObject(RootName).transform;
        root.SetParent(transform, false);

        if (floorPrefab != null)
        {
            var floor = Spawn(floorPrefab, root, "Floor");
            floor.transform.localPosition = new Vector3(0f, -floorThickness * 0.5f, 0f);
            floor.transform.localScale = new Vector3(gridWidth * cellSize, floorThickness, gridHeight * cellSize);
        }

        for (int y = 0; y < gridHeight; y++)
        for (int x = 0; x < gridWidth; x++)
        {
            var c = new Vector2Int(x, y);
            var type = GetCell(c);
            GameObject prefab = type == CellType.Wall ? wallPrefab : type == CellType.Brick ? brickPrefab : null;
            if (prefab == null) continue;

            var go = Spawn(prefab, root, $"{type}_{x}_{y}");
            go.transform.position = GridToWorld(c) + Vector3.up * (cellSize * 0.5f);
            go.transform.localScale = Vector3.one * cellSize;
            if (type == CellType.Brick) ApplyBrickVisual(go.transform);
            cellObjects[c] = go;
        }
    }

    /// <summary>Kecilkan hanya visual bata; alasnya tetap di lantai (pivot root = tengah kubus 1x1x1).</summary>
    void ApplyBrickVisual(Transform brick)
    {
        var visual = brick.Find(BrickVisualName);
        if (visual == null) return;
        visual.localScale = Vector3.one * brickVisualScale;
        visual.localPosition = new Vector3(0f, -(1f - brickVisualScale) * 0.5f, 0f);
    }

    void OnValidate()
    {
        // Perubahan brickVisualScale di Inspector langsung terlihat pada bata yang sudah ada.
        if (!gameObject.scene.IsValid()) return; // abaikan aset prefab
        for (int i = 0; i < transform.childCount; i++)
        {
            var container = transform.GetChild(i);
            if (container.name != RootName) continue;
            foreach (Transform child in container)
                if (child.name.StartsWith(nameof(CellType.Brick))) ApplyBrickVisual(child);
        }
    }

    static GameObject Spawn(GameObject prefab, Transform parent, string name)
    {
        GameObject go;
#if UNITY_EDITOR
        if (!Application.isPlaying)
            go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent); // tetap terhubung ke prefab
        else
#endif
            go = Instantiate(prefab, parent);
        go.name = name;
        return go;
    }

    void MarkDirty()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying && gameObject.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    // ------------------------------------------------------------------ Grid API

    public bool HasGrid => cells != null && cells.Length == gridWidth * gridHeight && cells.Length > 0;

    public bool IsInside(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < gridWidth && c.y < gridHeight;

    bool IsBorder(Vector2Int c) => c.x == 0 || c.y == 0 || c.x == gridWidth - 1 || c.y == gridHeight - 1;

    /// <summary>Isi petak. Di luar grid dianggap Wall.</summary>
    public CellType GetCell(Vector2Int c) =>
        HasGrid && IsInside(c) ? cells[c.y * gridWidth + c.x] : CellType.Wall;

    public void SetCell(Vector2Int c, CellType type)
    {
        if (HasGrid && IsInside(c)) cells[c.y * gridWidth + c.x] = type;
    }

    public bool IsWalkable(Vector2Int c) => GetCell(c) == CellType.Empty;

    /// <summary>Petak kosong dan tidak ada penghalang dinamis (bom, dll). Dipakai untuk gerakan.</summary>
    public bool IsPassable(Vector2Int c) => IsWalkable(c) && !IsBlocked(c);

    public bool IsBlocked(Vector2Int c) => blockers.ContainsKey(c);

    public void AddBlocker(Vector2Int c)
    {
        blockers.TryGetValue(c, out int n);
        blockers[c] = n + 1;
    }

    public void RemoveBlocker(Vector2Int c)
    {
        if (!blockers.TryGetValue(c, out int n)) return;
        if (n <= 1) blockers.Remove(c); else blockers[c] = n - 1;
    }

    /// <summary>GameObject Wall/Brick di petak tsb (null jika kosong atau belum generate di sesi ini).</summary>
    public GameObject GetCellObject(Vector2Int c) =>
        cellObjects.TryGetValue(c, out var go) ? go : null;

    /// <summary>Hapus bata di petak tsb (untuk dipakai sistem bom nanti). True jika ada bata yang dihapus.</summary>
    public bool DestroyBrick(Vector2Int c)
    {
        if (GetCell(c) != CellType.Brick) return false;
        SetCell(c, CellType.Empty);
        if (cellObjects.TryGetValue(c, out var go) && go != null)
        {
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }
        cellObjects.Remove(c);
        BrickDestroyed?.Invoke(c);
        return true;
    }

    /// <summary>Posisi dunia di tengah petak, pada permukaan lantai (y = posisi arena).</summary>
    public Vector3 GridToWorld(Vector2Int c)
    {
        int w = HasGrid ? gridWidth : width;
        int h = HasGrid ? gridHeight : height;
        var local = new Vector3((c.x - (w - 1) * 0.5f) * cellSize, 0f, (c.y - (h - 1) * 0.5f) * cellSize);
        return transform.position + local;
    }

    /// <summary>Petak grid terdekat dari posisi dunia (bisa di luar grid; cek dengan IsInside).</summary>
    public Vector2Int WorldToGrid(Vector3 world)
    {
        int w = HasGrid ? gridWidth : width;
        int h = HasGrid ? gridHeight : height;
        var local = world - transform.position;
        return new Vector2Int(
            Mathf.RoundToInt(local.x / cellSize + (w - 1) * 0.5f),
            Mathf.RoundToInt(local.z / cellSize + (h - 1) * 0.5f));
    }

    /// <summary>Petak spawn di 4 sudut dalam (di dalam tembok): kiri-bawah, kanan-bawah, kiri-atas, kanan-atas.</summary>
    public Vector2Int[] GetSpawnCorners()
    {
        int w = HasGrid ? gridWidth : width;
        int h = HasGrid ? gridHeight : height;
        return new[]
        {
            new Vector2Int(1, 1),
            new Vector2Int(w - 2, 1),
            new Vector2Int(1, h - 2),
            new Vector2Int(w - 2, h - 2),
        };
    }

    /// <summary>Petak sudut + 1 petak ke tiap arah ke dalam arena.</summary>
    public IEnumerable<Vector2Int> GetSpawnZoneCells()
    {
        int w = HasGrid ? gridWidth : width;
        int h = HasGrid ? gridHeight : height;
        foreach (var c in GetSpawnCorners())
        {
            int dx = c.x < w / 2 ? 1 : -1;
            int dy = c.y < h / 2 ? 1 : -1;
            yield return c;
            yield return new Vector2Int(c.x + dx, c.y);
            yield return new Vector2Int(c.x, c.y + dy);
        }
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        foreach (var c in GetSpawnCorners())
            Gizmos.DrawWireCube(GridToWorld(c) + Vector3.up * 0.05f, new Vector3(cellSize, 0.1f, cellSize));
    }
#endif
}
