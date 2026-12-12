using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Menghasilkan Sprite preview top-down untuk setiap map sesuai dimensi grid, tema warna,
/// dan titik spawn aktif berdasarkan jumlah pemain.
/// </summary>
public static class MapPreviewRenderer
{
    const int Width = 420;
    const int Height = 250;

    static readonly Dictionary<(MapId, int), Sprite> Cache = new Dictionary<(MapId, int), Sprite>();

    static readonly Color Ink = new Color(0.08f, 0.08f, 0.12f, 1f);
    static readonly Color[] PlayerBadgeColors =
    {
        new Color(0.24f, 0.70f, 1.00f), // P1 Biru
        new Color(1.00f, 0.34f, 0.30f), // P2 / CPU1 Merah
        new Color(0.26f, 0.84f, 0.42f), // P3 / CPU2 Hijau
        new Color(1.00f, 0.78f, 0.18f), // P4 / CPU3 Kuning
    };

    public static Sprite GetPreview(MapDefinition map, int playerCount)
    {
        if (map == null) return null;
        int shownSpawns = Mathf.Clamp(playerCount, map.MinPlayers, map.MaxPlayers);
        var key = (map.Id, shownSpawns);
        if (Cache.TryGetValue(key, out var existing) && existing != null) return existing;

        var sprite = BuildSprite(map, shownSpawns);
        Cache[key] = sprite;
        return sprite;
    }

    static Sprite BuildSprite(MapDefinition map, int shownSpawns)
    {
        var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
        {
            name = $"Preview_{map.Id}_{shownSpawns}",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        var px = new Color[Width * Height];

        int playW = map.Width - 2;
        int playH = map.Height - 2;

        // Skala sel agar ukuran relatif antar map (11x7 vs 13x11 vs 17x13) langsung terlihat.
        float maxTile = Mathf.Min((Width - 52f) / 15f, (Height - 44f) / 11f);
        float tileSize = maxTile;
        float islandW = playW * tileSize;
        float islandH = playH * tileSize;
        float left = (Width - islandW) * 0.5f;
        float bottom = (Height - islandH) * 0.5f + 4f;
        float right = left + islandW;
        float top = bottom + islandH;
        float cliffH = 12f;

        // Siapkan grid contoh yang deterministik
        var rng = new System.Random(12345);
        var cells = new CellType[map.Width, map.Height];
        var spawnSet = new HashSet<Vector2Int>();
        var cornerOrder = new[]
        {
            new Vector2Int(1, 1),
            new Vector2Int(map.Width - 2, map.Height - 2),
            new Vector2Int(map.Width - 2, 1),
            new Vector2Int(1, map.Height - 2),
        };
        foreach (var c in cornerOrder)
        {
            int dx = c.x < map.Width / 2 ? 1 : -1;
            int dy = c.y < map.Height / 2 ? 1 : -1;
            spawnSet.Add(c);
            spawnSet.Add(new Vector2Int(c.x + dx, c.y));
            spawnSet.Add(new Vector2Int(c.x, c.y + dy));
        }

        for (int gy = 0; gy < map.Height; gy++)
        for (int gx = 0; gx < map.Width; gx++)
        {
            var c = new Vector2Int(gx, gy);
            if (gx == 0 || gy == 0 || gx == map.Width - 1 || gy == map.Height - 1)
                cells[gx, gy] = CellType.Wall;
            else if (spawnSet.Contains(c))
                cells[gx, gy] = CellType.Empty;
            else if (gx % 2 == 0 && gy % 2 == 0)
                cells[gx, gy] = CellType.Wall;
            else
                cells[gx, gy] = rng.NextDouble() < 0.7 ? CellType.Brick : CellType.Empty;
        }

        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            float fx = x + 0.5f;
            float fy = y + 0.5f;

            // Jarak ke pulau (termasuk tebing bawah)
            float dx = Mathf.Max(left - fx, 0f, fx - right);
            float dy = Mathf.Max(bottom - cliffH - fy, 0f, fy - top);
            float distWater = Mathf.Sqrt(dx * dx + dy * dy);

            if (fx >= left && fx < right && fy >= bottom && fy < top)
            {
                int gx = 1 + Mathf.Clamp(Mathf.FloorToInt((fx - left) / tileSize), 0, playW - 1);
                int gy = 1 + Mathf.Clamp(Mathf.FloorToInt((fy - bottom) / tileSize), 0, playH - 1);
                float tx = (fx - left) / tileSize - (gx - 1);
                float ty = (fy - bottom) / tileSize - (gy - 1);

                bool checker = (gx + gy) % 2 == 0;
                Color col = checker ? map.FloorColorA : map.FloorColorB;

                var cellType = cells[gx, gy];
                if (cellType == CellType.Wall)
                {
                    float margin = 0.08f;
                    if (tx > margin && tx < 1f - margin && ty > margin && ty < 1f - margin)
                    {
                        float inner = Mathf.Min(Mathf.Min(tx - margin, 1f - margin - tx), Mathf.Min(ty - margin, 1f - margin - ty));
                        col = inner < 0.08f ? map.WallColor * 0.55f : Color.Lerp(map.WallColor, Color.white, ty * 0.25f);
                    }
                }
                else if (cellType == CellType.Brick)
                {
                    float margin = 0.14f;
                    if (tx > margin && tx < 1f - margin && ty > margin && ty < 1f - margin)
                    {
                        float inner = Mathf.Min(Mathf.Min(tx - margin, 1f - margin - tx), Mathf.Min(ty - margin, 1f - margin - ty));
                        col = inner < 0.07f ? map.BrickColor * 0.55f : map.BrickColor;
                    }
                }

                px[y * Width + x] = col;
            }
            else if (fx >= left && fx < right && fy >= bottom - cliffH && fy < bottom)
            {
                // Tebing pulau bagian depan
                float t = (fy - (bottom - cliffH)) / cliffH;
                px[y * Width + x] = t > 0.72f ? map.GroundLipColor : map.GroundCliffColor;
            }
            else
            {
                // Air di sekeliling pulau + busa tepi
                float depthT = Mathf.Clamp01(distWater / 48f);
                Color water = Color.Lerp(map.WaterShallowColor, map.WaterDeepColor, depthT);
                if (distWater < 5.5f)
                    water = Color.Lerp(Color.white, water, Mathf.Clamp01((distWater - 2.2f) / 3.3f));
                px[y * Width + x] = water;
            }
        }

        // Gambar titik spawn pemain di sudut pulau
        for (int i = 0; i < shownSpawns && i < cornerOrder.Length; i++)
        {
            var c = cornerOrder[i];
            float cx = left + (c.x - 0.5f) * tileSize;
            float cy = bottom + (c.y - 0.5f) * tileSize;
            float radius = tileSize * 0.36f;
            DrawCircle(px, cx, cy, radius + 2.2f, Ink);
            DrawCircle(px, cx, cy, radius, PlayerBadgeColors[i]);
        }

        tex.SetPixels(px);
        tex.Apply(false, false);

        return Sprite.Create(tex, new Rect(0, 0, Width, Height), new Vector2(0.5f, 0.5f), 100f);
    }

    static void DrawCircle(Color[] px, float cx, float cy, float r, Color col)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1));
        int x1 = Mathf.Min(Width - 1, Mathf.CeilToInt(cx + r + 1));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1));
        int y1 = Mathf.Min(Height - 1, Mathf.CeilToInt(cy + r + 1));

        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
            float a = Mathf.Clamp01(0.5f - (d - r)) * col.a;
            if (a <= 0f) continue;
            int idx = y * Width + x;
            px[idx] = Color.Lerp(px[idx], col, a);
        }
    }
}
