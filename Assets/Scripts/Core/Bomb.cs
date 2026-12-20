using System.Collections.Generic;
using UnityEngine;

/// <summary>Bom yang meledak setelah fuseTime: api menyebar ke 4 arah dan bisa memicu bom lain.</summary>
public class Bomb : MonoBehaviour
{
    public static readonly List<Bomb> All = new List<Bomb>();

    public float fuseTime = 3f;
    public int range = 2;
    public GameObject flamePrefab;
    public GameObject flashPrefab;
    public GameObject smokePrefab;

    public BombPlacer Owner { get; set; }
    public Vector2Int GridPos { get; private set; }

    public float Progress => Mathf.Clamp01(timer / fuseTime);

    public float TimeLeft => Mathf.Max(0f, fuseTime - timer);

    static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    float timer;
    bool exploded;

    void Awake()
    {
        GridPos = ArenaGenerator.WorldToGrid(transform.position);
        All.Add(this);
    }

    void OnDestroy()
    {
        All.Remove(this);
    }

    void Update()
    {
        timer += Time.deltaTime;
        if (timer >= fuseTime) Explode();
    }

    public void SetColor(Color color)
    {
        var rend = GetComponentInChildren<Renderer>();
        if (rend == null) return;
        var block = new MaterialPropertyBlock();
        rend.GetPropertyBlock(block, 0);
        block.SetColor("_BaseColor", color);
        rend.SetPropertyBlock(block, 0);
    }

    public static Bomb At(Vector2Int p)
    {
        foreach (var b in All)
            if (b.GridPos == p) return b;
        return null;
    }

    /// <summary>Petak yang terkena ledakan. Dipakai juga oleh bot untuk memperkirakan bahaya.</summary>
    public static List<Vector2Int> GetBlastTiles(Vector2Int center, int range)
    {
        var arena = ArenaGenerator.Instance;
        var result = new List<Vector2Int> { center };
        foreach (var dir in Directions)
        {
            for (int i = 1; i <= range; i++)
            {
                Vector2Int p = center + dir * i;
                var tile = arena.GetTile(p.x, p.y);
                if (tile == ArenaGenerator.Tile.Wall) break;
                result.Add(p);
                if (tile == ArenaGenerator.Tile.Crate) break;
                if (At(p) != null) break;
            }
        }
        return result;
    }

    public void Explode()
    {
        if (exploded) return; // mencegah meledak dua kali saat berantai
        exploded = true;
        All.Remove(this);

        var arena = ArenaGenerator.Instance;
        foreach (var p in GetBlastTiles(GridPos, range))
        {
            // Api dulu, baru peti: supaya power-up yang jatuh dari peti tidak ikut terbakar.
            Instantiate(flamePrefab, ArenaGenerator.GridToWorld(p.x, p.y), Quaternion.identity);

            if (arena.GetTile(p.x, p.y) == ArenaGenerator.Tile.Crate)
                arena.DestroyCrate(p);

            var other = At(p);
            if (other != null) other.Explode(); // ledakan berantai
        }

        if (flashPrefab != null)
            Instantiate(flashPrefab, transform.position + Vector3.up * 0.5f, Quaternion.identity);
        if (smokePrefab != null)
            Instantiate(smokePrefab, transform.position, Quaternion.identity);

        AudioManager.Play(AudioManager.Sfx.Explosion);
        if (Owner != null) Owner.OnBombExploded();
        Destroy(gameObject);
    }
}
