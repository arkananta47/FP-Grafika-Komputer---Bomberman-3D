using UnityEngine;

/// <summary>Menyusun arena grid dari prefab. Petak (x, y) berada di posisi dunia (x, 0, y).</summary>
public class ArenaGenerator : MonoBehaviour
{
    public enum Tile { Empty, Wall, Crate }

    public static ArenaGenerator Instance { get; private set; }

    Tile[,] tiles;
    GameObject[,] crates;

    [Header("Ukuran arena (termasuk tembok keliling)")]
    public int width = 15;
    public int height = 13;

    [Header("Prefab")]
    public GameObject floorPrefab;
    public GameObject wallPrefab;
    public GameObject cratePrefab;

    [Header("Peti")]
    [Range(0f, 1f)] public float crateDensity = 0.7f;
    public int seed = 12345;
    [Tooltip("Aktif: seed diacak setiap pertandingan, jadi susunan peti selalu berbeda (procedural). " +
             "Matikan untuk memakai seed di atas (susunan selalu sama).")]
    public bool randomSeed = true;

    [Header("Efek")]
    public GameObject crateDebrisPrefab;

    [Header("Power-up dari peti")]
    public GameObject[] powerUpPrefabs;
    [Range(0f, 1f)] public float dropChance = 0.3f;

    [Tooltip("Petak yang harus tetap kosong, misalnya tempat pemain muncul.")]
    public Vector2Int[] clearTiles =
    {
        new Vector2Int(1, 1), new Vector2Int(2, 1), new Vector2Int(1, 2), // spawn pemain
        new Vector2Int(13, 11), new Vector2Int(12, 11), new Vector2Int(13, 10) // spawn bot
    };

    void Awake()
    {
        Instance = this;
        Build();
    }

    public static Vector3 GridToWorld(int x, int y)
    {
        return new Vector3(x, 0f, y);
    }

    public static Vector2Int WorldToGrid(Vector3 position)
    {
        return new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));
    }

    public Tile GetTile(int x, int y)
    {
        if (x < 0 || y < 0 || x >= width || y >= height) return Tile.Wall;
        return tiles[x, y];
    }

    public bool IsWalkable(int x, int y)
    {
        return GetTile(x, y) == Tile.Empty;
    }

    [ContextMenu("Build Arena")]
    public void Build()
    {
        Clear();
        if (randomSeed && Application.isPlaying)
        {
            seed = Random.Range(0, 100000);
            Debug.Log("Seed arena: " + seed);
        }
        var random = new System.Random(seed);
        tiles = new Tile[width, height];
        crates = new GameObject[width, height];

        var floor = Instantiate(floorPrefab, transform);
        floor.name = "Floor";
        floor.transform.localPosition = new Vector3((width - 1) / 2f, 0f, (height - 1) / 2f);
        floor.transform.localScale = new Vector3(width, 1f, height);
        SetFloorTiling(floor);

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                if (IsWall(x, y))
                {
                    tiles[x, y] = Tile.Wall;
                    Spawn(wallPrefab, x, y, "Wall");
                }
                else if (!IsClear(x, y) && random.NextDouble() < crateDensity)
                {
                    tiles[x, y] = Tile.Crate;
                    crates[x, y] = Spawn(cratePrefab, x, y, "Crate");
                }
                else
                {
                    tiles[x, y] = Tile.Empty;
                }
            }
        }
    }

    [Tooltip("Berapa petak yang dicakup satu gambar tekstur lantai (T_Grass = papan catur 2x2).")]
    public float tilesPerTexture = 2f;

    // MaterialPropertyBlock: tiling hanya berubah untuk objek ini, material aslinya tetap.
    void SetFloorTiling(GameObject floor)
    {
        var rend = floor.GetComponentInChildren<Renderer>();
        var block = new MaterialPropertyBlock();
        rend.GetPropertyBlock(block);
        block.SetVector("_BaseMap_ST", new Vector4(width / tilesPerTexture, height / tilesPerTexture, 0f, 0f));
        rend.SetPropertyBlock(block);
    }

    // Tembok keliling, ditambah pilar di setiap petak yang x dan y-nya genap.
    public bool IsWall(int x, int y)
    {
        bool border = x == 0 || y == 0 || x == width - 1 || y == height - 1;
        bool pillar = x % 2 == 0 && y % 2 == 0;
        return border || pillar;
    }

    bool IsClear(int x, int y)
    {
        foreach (var t in clearTiles)
            if (t.x == x && t.y == y) return true;
        return false;
    }

    GameObject Spawn(GameObject prefab, int x, int y, string label)
    {
        var go = Instantiate(prefab, transform);
        go.name = label + " (" + x + "," + y + ")";
        go.transform.localPosition = GridToWorld(x, y);
        return go;
    }

    public void DestroyCrate(Vector2Int p)
    {
        if (GetTile(p.x, p.y) != Tile.Crate) return;
        tiles[p.x, p.y] = Tile.Empty;
        if (crates[p.x, p.y] != null) Destroy(crates[p.x, p.y]);
        crates[p.x, p.y] = null;
        if (crateDebrisPrefab != null)
            Instantiate(crateDebrisPrefab, GridToWorld(p.x, p.y), Quaternion.identity);

        if (powerUpPrefabs != null && powerUpPrefabs.Length > 0 && Random.value < dropChance)
        {
            var prefab = powerUpPrefabs[Random.Range(0, powerUpPrefabs.Length)];
            Instantiate(prefab, GridToWorld(p.x, p.y), Quaternion.identity);
        }
    }

    void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
    }
}
