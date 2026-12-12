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
/// Baris/kolom terluar adalah tembok permanen (tetap Wall di data grid), tapi tidak dibuat objeknya:
/// lantai hanya menutup area yang bisa dimainkan, berupa "pulau" tanah (sisi tanah + rumput) yang
/// dikelilingi air (Custom/ToonWater).
/// Arena berpusat di posisi GameObject ini.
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
    [Tooltip("Variasi obstacle yang bisa dihancurkan (mis. pohon, semak). Dipilih acak per petak (stabil untuk seed yang sama). Kosong = pakai brickPrefab.")]
    public GameObject[] brickVariants;
    [Tooltip("Putar visual obstacle secara acak di sumbu Y supaya tidak seragam.")]
    public bool randomBrickRotation = true;

    [Header("Behaviour")]
    public bool generateOnStart = true;
    [Tooltip("Tebal balok lantai (unit). Harus lebih dalam dari permukaan air supaya dasarnya tidak terlihat.")]
    [Min(0.01f)] public float floorThickness = 1.5f;

    [Header("Visual")]
    [Tooltip("Skala visual balok bata (anak 'Visual' di prefab Brick). Collider & logika grid tetap 1 petak; alas tetap menempel di lantai.")]
    [Range(0.5f, 1f)] public float brickVisualScale = 0.85f;
    const string BrickVisualName = "Visual";
    [Tooltip("Tinggi tembok/pilar di dalam arena (bagian dari 1 petak). Balok diturunkan ke dalam lantai, tidak dipipihkan, supaya tekstur tidak gepeng.")]
    [Range(0.2f, 1f)] public float innerWallHeight = 0.5f;
    [Tooltip("Material lantai opsional (jika kosong, memakai material bawaan floorPrefab).")]
    public Material floorMaterial;
    [Tooltip("Material tembok opsional (jika kosong, memakai material bawaan wallPrefab).")]
    public Material wallMaterialOverride;
    [Tooltip("Material bata opsional (jika kosong, memakai material bawaan brickPrefab).")]
    public Material brickMaterialOverride;

    [Header("Water")]
    [Tooltip("Material air di sekeliling arena (shader Custom/ToonWater). Kosong = tanpa air.")]
    public Material waterMaterial;
    [Tooltip("Tinggi permukaan air relatif ke permukaan lantai (negatif = di bawah lantai).")]
    public float waterLevel = -1f;
    [Tooltip("Lebar air di sekeliling pulau, dalam petak.")]
    [Min(0.1f)] public float waterWidthCells = 1f;
    [Tooltip("Tebal badan air di bawah permukaannya (unit); sisi badan air terlihat di tepi luar.")]
    [Min(0.05f)] public float waterDepth = 0.6f;
    const string WaterName = "Water";

    [Header("Ground Sides")]
    [Tooltip("Material sisi tanah pulau (tekstur T_GroundSide, rumput di atas). Kosong = sisi lantai polos.")]
    public Material groundSideMaterial;
    [Tooltip("Rasio lebar:tinggi tekstur sisi tanah (T_GroundSide 1024x512 = 2).")]
    [Min(0.1f)] public float groundSideTextureAspect = 2f;
    [Tooltip("Seberapa dalam sisi tanah masuk ke bawah permukaan air (unit).")]
    [Min(0f)] public float groundSideUnderwater = 0.15f;
    const string GroundSideName = "GroundSides";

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
    public int ShrinkLevel { get; private set; }
    public int MaxShrinkLayers => Mathf.Min(2, Mathf.Max(0, ((HasGrid ? Mathf.Min(gridWidth, gridHeight) : Mathf.Min(width, height)) - 3) / 2));
    public bool CanShrink => HasGrid && ShrinkLevel < MaxShrinkLayers;
    public float ShrinkWarningTimeLeft { get; private set; } = -1f;
    public bool HasShrinkWarning => ShrinkWarningTimeLeft >= 0f && CanShrink;

    int ActiveWidth => Mathf.Max(1, (HasGrid ? gridWidth : width) - 2 - 2 * ShrinkLevel);
    int ActiveHeight => Mathf.Max(1, (HasGrid ? gridHeight : height) - 2 - 2 * ShrinkLevel);

    GameObject warningOverlay;
    Material warningMaterial;
    int warningRingBuilt = -1;

    /// <summary>Dipanggil setiap kali bata hancur (mis. untuk menjatuhkan power-up).</summary>
    public event System.Action<Vector2Int> BrickDestroyed;

    void Awake()
    {
        bool isGameplayScene = FindAnyObjectByType<MainMenuUI>() == null;
        if (generateOnStart && isGameplayScene)
            MatchArenaSetup.ApplySelectedMap(this);

        if (!generateOnStart) { ApplyMaterialOverrides(); return; }
        if (randomizeSeedOnPlay) seed = Random.Range(int.MinValue, int.MaxValue);
        Generate();

        if (isGameplayScene)
            MatchArenaSetup.SetupMatchParticipants(this);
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
        ShrinkLevel = 0;
        ClearShrinkWarning();
        MarkDirty();
    }

    void BuildGridData()
    {
        ShrinkLevel = 0;
        ClearShrinkWarning();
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
            // Hanya area yang bisa dimainkan (tanpa ring tembok luar); tiling M_Floor diset untuk ukuran ini.
            floor.transform.localScale = new Vector3(ActiveWidth * cellSize, floorThickness, ActiveHeight * cellSize);
            if (floorMaterial != null && floor.TryGetComponent(out MeshRenderer floorMr))
                floorMr.sharedMaterial = floorMaterial;
        }

        for (int y = 0; y < gridHeight; y++)
        for (int x = 0; x < gridWidth; x++)
        {
            var c = new Vector2Int(x, y);
            var type = GetCell(c);
            if (IsBorder(c)) continue; // tembok luar: hanya data grid, visualnya garis batas
            GameObject prefab = type == CellType.Wall ? wallPrefab : type == CellType.Brick ? PickBrickPrefab(c) : null;
            if (prefab == null) continue;

            var go = Spawn(prefab, root, $"{type}_{x}_{y}");
            go.transform.position = GridToWorld(c) + Vector3.up * (cellSize * 0.5f);
            go.transform.localScale = Vector3.one * cellSize;
            if (type == CellType.Brick)
            {
                ApplyBrickVisual(go.transform);
                var visual = go.transform.Find(BrickVisualName);
                if (visual != null)
                {
                    if (brickMaterialOverride != null && visual.TryGetComponent(out MeshRenderer brickMr))
                        brickMr.sharedMaterial = brickMaterialOverride;
                    if (randomBrickRotation)
                    {
                        // Peti (brickPrefab) tetap lurus dengan grid: putar kelipatan 90°. Pohon bebas.
                        float yaw = prefab == brickPrefab ? Mathf.Floor(CellHash(c, 7) * 4f) * 90f : CellHash(c, 7) * 360f;
                        visual.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    }
                }
            }
            else
            {
                if (wallMaterialOverride != null && go.TryGetComponent(out MeshRenderer wallMr))
                    wallMr.sharedMaterial = wallMaterialOverride;
                go.transform.position += Vector3.down * (cellSize * (1f - innerWallHeight));
            }
            cellObjects[c] = go;
        }

        SpawnGroundSides(root, ActiveWidth, ActiveHeight);
        SpawnWater(root);
        ApplyMaterialOverrides();
    }

    /// <summary>
    /// Dinding tanah di 4 sisi lantai: satu mesh, dari permukaan lantai sampai sedikit di bawah air.
    /// UV u mengikuti keliling (meter / lebar ubin tekstur) supaya tekstur tersambung di sudut, v = 0 (bawah)..1 (atas).
    /// </summary>
    void SpawnGroundSides(Transform root, int areaWidth, int areaHeight)
    {
        if (groundSideMaterial == null) return;
        float hx = areaWidth * cellSize * 0.5f + 0.003f; // sedikit di luar sisi balok lantai
        float hz = areaHeight * cellSize * 0.5f + 0.003f;
        float bottom = Mathf.Min(waterLevel - groundSideUnderwater, -0.01f);
        float tileWidth = -bottom * groundSideTextureAspect;

        // Keliling berlawanan arah jarum jam dilihat dari atas → muka depan menghadap ke luar.
        var corners = new[] { new Vector3(-hx, 0f, -hz), new Vector3(hx, 0f, -hz), new Vector3(hx, 0f, hz), new Vector3(-hx, 0f, hz) };
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float u = 0f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = corners[i], b = corners[(i + 1) % 4];
            Vector3 dir = (b - a).normalized;
            var n = new Vector3(dir.z, 0f, -dir.x);
            float u2 = u + Vector3.Distance(a, b) / tileWidth;
            int v0 = verts.Count;
            verts.Add(a); verts.Add(b);
            verts.Add(a + Vector3.up * bottom); verts.Add(b + Vector3.up * bottom);
            uvs.Add(new Vector2(u, 1f)); uvs.Add(new Vector2(u2, 1f));
            uvs.Add(new Vector2(u, 0f)); uvs.Add(new Vector2(u2, 0f));
            for (int k = 0; k < 4; k++) normals.Add(n);
            tris.AddRange(new[] { v0, v0 + 1, v0 + 3, v0, v0 + 3, v0 + 2 });
            u = u2;
        }

        var mesh = new Mesh { name = "GroundSidesMesh" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();

        var go = new GameObject(GroundSideName);
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = groundSideMaterial;
    }

    void SpawnWater(Transform root)
    {
        if (waterMaterial == null) return;
        // Badan air = kubus selebar area main + waterWidthCells petak di tiap sisi. Bagian atasnya yang tertutup
        // pulau tidak terlihat; sisi luarnya digambar shader sebagai badan air.
        var go = new GameObject(WaterName);
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, waterLevel - waterDepth * 0.5f, 0f);
        float extra = 2f * waterWidthCells * cellSize;
        go.transform.localScale = new Vector3((gridWidth - 2) * cellSize + extra, waterDepth, (gridHeight - 2) * cellSize + extra);
        go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = waterMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>
    /// Tiling lantai + beri tahu shader air letak tepi arena (untuk busa). Lewat MaterialPropertyBlock supaya aset material
    /// tidak berubah; property block tidak tersimpan di scene, jadi dipanggil ulang di Awake/OnValidate.
    /// </summary>
    void ApplyMaterialOverrides()
    {
        ApplyFloorTiling();
        var rect = new Vector4(transform.position.x, transform.position.z,
                               ActiveWidth * cellSize * 0.5f, ActiveHeight * cellSize * 0.5f);
        for (int i = 0; i < transform.childCount; i++)
        {
            var container = transform.GetChild(i);
            if (container.name != RootName) continue;
            var water = container.Find(WaterName);
            if (water == null || !water.TryGetComponent(out MeshRenderer mr)) continue;
            var block = new MaterialPropertyBlock();
            mr.GetPropertyBlock(block);
            block.SetVector(ArenaRectId, rect);
            mr.SetPropertyBlock(block);
        }
    }

    static readonly int ArenaRectId = Shader.PropertyToID("_ArenaRect");
    static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

    /// <summary>
    /// Tekstur lantai (T_Grass = 2x2 kotak) diulang tepat 1 kali per petak: tiap petak berisi 2 hijau tua + 2 hijau muda.
    /// Lewat property block (tidak mengubah M_Floor), jadi ikut ukuran arena berapa pun.
    /// </summary>
    void ApplyFloorTiling()
    {
        int w = ActiveWidth;
        int h = ActiveHeight;
        for (int i = 0; i < transform.childCount; i++)
        {
            var container = transform.GetChild(i);
            if (container.name != RootName) continue;
            var floor = container.Find("Floor");
            if (floor == null || !floor.TryGetComponent(out MeshRenderer mr)) continue;
            var block = new MaterialPropertyBlock();
            mr.GetPropertyBlock(block);
            block.SetVector(BaseMapStId, new Vector4(w, h, 0f, 0f));
            mr.SetPropertyBlock(block);
        }
    }

    GameObject PickBrickPrefab(Vector2Int c)
    {
        if (brickVariants == null || brickVariants.Length == 0) return brickPrefab;
        int i = Mathf.Min(brickVariants.Length - 1, (int)(CellHash(c, 3) * brickVariants.Length));
        return brickVariants[i] != null ? brickVariants[i] : brickPrefab;
    }

    /// <summary>Angka acak 0..1 yang tetap untuk petak + seed yang sama.</summary>
    float CellHash(Vector2Int c, int salt)
    {
        unchecked
        {
            uint h = (uint)(c.x * 73856093) ^ (uint)(c.y * 19349663) ^ (uint)(seed * 83492791) ^ (uint)(salt * 2654435761u);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFFFF) / (float)0x1000000;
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
        ApplyMaterialOverrides();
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

    public bool IsInActiveBounds(Vector2Int c)
    {
        int minX = 1 + ShrinkLevel;
        int maxX = gridWidth - 2 - ShrinkLevel;
        int minY = 1 + ShrinkLevel;
        int maxY = gridHeight - 2 - ShrinkLevel;
        return c.x >= minX && c.x <= maxX && c.y >= minY && c.y <= maxY;
    }

    public bool IsOnShrinkRing(Vector2Int c, int ringIndex)
    {
        if (!HasGrid || ringIndex < 1) return false;
        int minX = ringIndex, maxX = gridWidth - 1 - ringIndex;
        int minY = ringIndex, maxY = gridHeight - 1 - ringIndex;
        return c.x >= minX && c.x <= maxX && c.y >= minY && c.y <= maxY
               && (c.x == minX || c.x == maxX || c.y == minY || c.y == maxY);
    }

    public IEnumerable<Vector2Int> GetShrinkRingCells(int ringIndex)
    {
        if (!HasGrid || ringIndex < 1) yield break;
        int minX = ringIndex, maxX = gridWidth - 1 - ringIndex;
        int minY = ringIndex, maxY = gridHeight - 1 - ringIndex;
        if (minX > maxX || minY > maxY) yield break;

        for (int x = minX; x <= maxX; x++) yield return new Vector2Int(x, minY);
        if (maxY > minY)
            for (int x = minX; x <= maxX; x++) yield return new Vector2Int(x, maxY);
        for (int y = minY + 1; y < maxY; y++)
        {
            yield return new Vector2Int(minX, y);
            if (maxX > minX) yield return new Vector2Int(maxX, y);
        }
    }

    /// <summary>Tampilkan peringatan visual pada ring terluar yang akan segera menyusut.</summary>
    public void SetShrinkWarning(float timeLeft)
    {
        if (timeLeft < 0f || !CanShrink) { ClearShrinkWarning(); return; }
        ShrinkWarningTimeLeft = timeLeft;

        int nextRing = ShrinkLevel + 1;
        if (warningOverlay == null || warningRingBuilt != nextRing)
            BuildWarningOverlay(nextRing);

        if (warningOverlay != null)
        {
            warningOverlay.SetActive(true);
            if (warningMaterial != null)
            {
                float speed = Mathf.Lerp(14f, 5f, Mathf.Clamp01(timeLeft / 5f));
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * speed);
                warningMaterial.color = new Color(1f, 0.22f, 0.12f, Mathf.Lerp(0.18f, 0.55f, pulse));
            }
        }
    }

    public void ClearShrinkWarning()
    {
        ShrinkWarningTimeLeft = -1f;
        if (warningOverlay != null) warningOverlay.SetActive(false);
    }

    /// <summary>Menyempitkan area permainan sebanyak 1 blok dari tiap sisi (maksimal 2 lapis).</summary>
    public bool ShrinkArena()
    {
        if (!CanShrink) return false;
        ClearShrinkWarning();
        ShrinkLevel++;
        int ring = ShrinkLevel;

        foreach (var c in GetShrinkRingCells(ring))
        {
            SetCell(c, CellType.Wall);
            if (cellObjects.TryGetValue(c, out var go) && go != null)
            {
                if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
            }
            cellObjects.Remove(c);

            if (Application.isPlaying)
            {
                var pu = PowerUp.FindAt(c);
                if (pu != null) Destroy(pu.gameObject);
                var bomb = Bomb.FindAt(c);
                if (bomb != null)
                {
                    bomb.enabled = false;
                    Destroy(bomb.gameObject);
                }
            }
        }

        if (Application.isPlaying)
        {
            for (int i = CharacterHealth.All.Count - 1; i >= 0; i--)
            {
                var h = CharacterHealth.All[i];
                if (h != null && h.IsAlive && !IsInActiveBounds(h.CurrentCell))
                    h.Kill();
            }
        }

        UpdateIslandVisuals();
        MarkDirty();
        return true;
    }

    void UpdateIslandVisuals()
    {
        int w = ActiveWidth;
        int h = ActiveHeight;
        for (int i = 0; i < transform.childCount; i++)
        {
            var container = transform.GetChild(i);
            if (container.name != RootName) continue;

            var floor = container.Find("Floor");
            if (floor != null)
                floor.localScale = new Vector3(w * cellSize, floorThickness, h * cellSize);

            var oldSides = container.Find(GroundSideName);
            if (oldSides != null)
            {
                if (Application.isPlaying) Destroy(oldSides.gameObject);
                else DestroyImmediate(oldSides.gameObject);
            }
            SpawnGroundSides(container, w, h);
        }
        ApplyMaterialOverrides();
    }

    void BuildWarningOverlay(int ringIndex)
    {
        warningRingBuilt = ringIndex;
        if (warningOverlay == null)
        {
            warningOverlay = new GameObject("ShrinkWarningOverlay");
            warningOverlay.transform.SetParent(transform, false);
            warningOverlay.AddComponent<MeshFilter>();
            var mr = warningOverlay.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            warningMaterial = new Material(shader);
            mr.sharedMaterial = warningMaterial;
        }

        var verts = new List<Vector3>();
        var tris = new List<int>();
        float half = cellSize * 0.48f;
        const float y = 0.02f;

        foreach (var c in GetShrinkRingCells(ringIndex))
        {
            Vector3 center = GridToWorld(c) - transform.position;
            int v0 = verts.Count;
            verts.Add(new Vector3(center.x - half, y, center.z - half));
            verts.Add(new Vector3(center.x - half, y, center.z + half));
            verts.Add(new Vector3(center.x + half, y, center.z + half));
            verts.Add(new Vector3(center.x + half, y, center.z - half));
            tris.Add(v0); tris.Add(v0 + 1); tris.Add(v0 + 2);
            tris.Add(v0); tris.Add(v0 + 2); tris.Add(v0 + 3);
        }

        var mf = warningOverlay.GetComponent<MeshFilter>();
        var mesh = mf.sharedMesh != null ? mf.sharedMesh : new Mesh { name = "ShrinkWarningMesh" };
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;
    }

    void OnDestroy()
    {
        if (warningMaterial != null)
        {
            if (Application.isPlaying) Destroy(warningMaterial);
            else DestroyImmediate(warningMaterial);
        }
    }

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

    /// <summary>
    /// Urutan titik spawn adil untuk 2–4 pemain: 2 pemain berseberangan diagonal (kiri-bawah & kanan-atas),
    /// diikuti kanan-bawah dan kiri-atas.
    /// </summary>
    public Vector2Int[] GetSpawnOrder()
    {
        int w = HasGrid ? gridWidth : width;
        int h = HasGrid ? gridHeight : height;
        return new[]
        {
            new Vector2Int(1, 1),
            new Vector2Int(w - 2, h - 2),
            new Vector2Int(w - 2, 1),
            new Vector2Int(1, h - 2),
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
