using UnityEngine;

/// <summary>
/// Menghasilkan tekstur kartun prosedural untuk map baru (Small Arena: gurun pasir,
/// Large Arena: benteng es/salju) sesuai tata letak UV BlockCube.obj dan GroundSides.
/// </summary>
public static class MapTextureUtility
{
    public const int FloorSize = 512;
    public const int BlockWidth = 512;
    public const int BlockHeight = 256;

    public static Texture2D CreateFloorTexture(MapDefinition map)
    {
        var tex = new Texture2D(FloorSize, FloorSize, TextureFormat.RGBA32, true)
        {
            name = $"T_Floor_{map.ThemeKey}",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
        };

        int half = FloorSize / 2;
        var px = new Color[FloorSize * FloorSize];
        bool isDesert = map.Id == MapId.SmallArena;

        for (int y = 0; y < FloorSize; y++)
        for (int x = 0; x < FloorSize; x++)
        {
            bool qx = x >= half;
            bool qy = y >= half;
            bool dark = qx == qy;
            Color baseCol = dark ? map.FloorColorA : map.FloorColorB;

            // Koordinat lokal dalam satu kuadran (0..1)
            float lx = (x % half) / (float)half;
            float ly = (y % half) / (float)half;

            // Garis tepi halus antar ubin 2x2
            float edge = Mathf.Min(Mathf.Min(lx, 1f - lx), Mathf.Min(ly, 1f - ly));
            if (edge < 0.028f)
                baseCol = Color.Lerp(baseCol, baseCol * 0.88f, 1f - edge / 0.028f);

            if (isDesert)
            {
                // Riak pasir bergelombang + kerikil kecil
                float wave = Mathf.Sin((lx * 6f + ly * 1.4f) * Mathf.PI * 2f + (dark ? 0f : 1.3f));
                if (wave > 0.65f)
                    baseCol = Color.Lerp(baseCol, baseCol * 1.07f, (wave - 0.65f) / 0.35f * 0.6f);

                float pebble = CircleMask(lx, ly, 0.24f, 0.32f, 0.026f)
                             + CircleMask(lx, ly, 0.72f, 0.74f, 0.020f)
                             + CircleMask(lx, ly, 0.68f, 0.25f, 0.016f);
                if (pebble > 0f)
                    baseCol = Color.Lerp(baseCol, new Color(0.72f, 0.48f, 0.24f), Mathf.Clamp01(pebble) * 0.65f);
            }
            else
            {
                // Faset kristal salju/es + kilau lembut di sudut ubin
                float facet = Mathf.Sin((lx * 3f - ly * 2f) * Mathf.PI * 2f);
                if (facet > 0.72f)
                    baseCol = Color.Lerp(baseCol, Color.white, (facet - 0.72f) / 0.28f * 0.35f);

                float sparkle = DiamondMask(lx, ly, 0.25f, 0.72f, 0.045f)
                              + DiamondMask(lx, ly, 0.74f, 0.30f, 0.036f);
                if (sparkle > 0f)
                    baseCol = Color.Lerp(baseCol, Color.white, Mathf.Clamp01(sparkle) * 0.75f);
            }

            px[y * FloorSize + x] = baseCol;
        }

        tex.SetPixels(px);
        tex.Apply(true, false);
        return tex;
    }

    /// <summary>
    /// Tekstur dinding pulau 2:1 (v=1 atas berombak/bibir lantai, v=0..0.72 tebing berlapis).
    /// </summary>
    public static Texture2D CreateGroundSideTexture(MapDefinition map)
    {
        var tex = new Texture2D(BlockWidth, BlockHeight, TextureFormat.RGBA32, true)
        {
            name = $"T_GroundSide_{map.ThemeKey}",
            wrapModeU = TextureWrapMode.Repeat,
            wrapModeV = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        var px = new Color[BlockWidth * BlockHeight];
        Color lip = map.GroundLipColor;
        Color lipDark = lip * 0.80f;
        Color cliff = map.GroundCliffColor;
        Color cliffDark = cliff * 0.78f;
        Color pebbleCol = Color.Lerp(cliff, Color.white, 0.28f);

        for (int y = 0; y < BlockHeight; y++)
        {
            float v = y / (float)(BlockHeight - 1);
            for (int x = 0; x < BlockWidth; x++)
            {
                float u = x / (float)BlockWidth;
                float scallop = 0.68f + 0.045f * Mathf.Sin(u * Mathf.PI * 10f)
                                      + 0.025f * Mathf.Cos(u * Mathf.PI * 22f);

                Color c;
                if (v >= scallop)
                {
                    float band = Mathf.SmoothStep(scallop, scallop + 0.08f, v);
                    c = Color.Lerp(lipDark, lip, band);
                }
                else
                {
                    float shadow = Mathf.Clamp01((scallop - v) / 0.06f);
                    float strata = Mathf.Sin((v * 5f + 0.15f * Mathf.Sin(u * Mathf.PI * 6f)) * Mathf.PI * 2f);
                    c = Color.Lerp(cliff, cliffDark, strata * 0.5f + 0.5f);
                    c = Color.Lerp(cliffDark * 0.7f, c, shadow);

                    // Kerikil / lapisan batu kecil yang seamless secara horizontal
                    float p1 = CircleMaskRepeatU(u, v, 0.15f, 0.42f, 0.032f, 0.5f);
                    float p2 = CircleMaskRepeatU(u, v, 0.48f, 0.25f, 0.025f, 0.5f);
                    float p3 = CircleMaskRepeatU(u, v, 0.78f, 0.50f, 0.028f, 0.5f);
                    float pm = Mathf.Clamp01(p1 + p2 + p3);
                    if (pm > 0f) c = Color.Lerp(c, pebbleCol, pm * 0.7f);
                }

                c.a = 1f;
                px[y * BlockWidth + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply(true, false);
        return tex;
    }

    /// <summary>
    /// Tekstur Wall/Pilar untuk BlockCube.obj (2:1): kiri = permukaan atas oktagonal, kanan = susunan batu sisi.
    /// </summary>
    public static Texture2D CreateWallTexture(MapDefinition map)
    {
        var tex = new Texture2D(BlockWidth, BlockHeight, TextureFormat.RGBA32, true)
        {
            name = $"T_Wall_{map.ThemeKey}",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
        };

        int half = BlockWidth / 2;
        var px = new Color[BlockWidth * BlockHeight];
        Color mortar = map.WallColor * 0.36f;
        Color stoneDark = map.WallColor * 0.76f;
        Color stoneMid = map.WallColor;
        Color stoneLight = Color.Lerp(map.WallColor, Color.white, 0.38f);
        Color accent = map.Id == MapId.SmallArena
            ? new Color(0.95f, 0.75f, 0.35f)
            : new Color(0.75f, 0.92f, 1.0f);

        for (int y = 0; y < BlockHeight; y++)
        for (int x = 0; x < BlockWidth; x++)
        {
            bool isSide = x >= half;
            float u = (x % half) / (float)half;
            float v = y / (float)BlockHeight;

            Color c;
            if (!isSide)
            {
                // Kiri: tutup atas pilar berbingkai dengan aksen tengah
                float dx = Mathf.Abs(u - 0.5f);
                float dy = Mathf.Abs(v - 0.5f);
                float box = Mathf.Max(dx, dy);
                float bevel = Mathf.Max(dx + dy * 0.45f, dy + dx * 0.45f);

                if (box > 0.44f) c = mortar;
                else if (bevel > 0.36f && box < 0.41f) c = Color.Lerp(stoneMid, stoneLight, v * 0.65f);
                else if (box > 0.29f && box <= 0.33f) c = mortar;
                else if (box < 0.13f) c = Color.Lerp(stoneMid, accent, 0.45f);
                else c = Color.Lerp(stoneDark, stoneLight, 0.35f + (v - u) * 0.3f);
            }
            else
            {
                // Kanan: bata batu bertingkat 3 baris
                int row = Mathf.Clamp(Mathf.FloorToInt(v * 3f), 0, 2);
                float rv = (v * 3f) - row;
                float ru = (u * 2f + (row % 2 == 1 ? 0.5f : 0f)) % 1f;

                float edgeU = Mathf.Min(ru, 1f - ru);
                float edgeV = Mathf.Min(rv, 1f - rv);
                if (edgeU < 0.055f || edgeV < 0.08f)
                {
                    c = mortar;
                }
                else
                {
                    float topShade = Mathf.SmoothStep(0.08f, 0.92f, rv);
                    c = Color.Lerp(stoneDark, stoneMid, topShade);
                    if (rv > 0.80f && edgeU > 0.10f) c = Color.Lerp(c, stoneLight, 0.55f);
                }
            }

            c.a = 1f;
            px[y * BlockWidth + x] = c;
        }

        tex.SetPixels(px);
        tex.Apply(true, false);
        return tex;
    }

    /// <summary>
    /// Tekstur Brick/Obstacle yang bisa dihancurkan untuk BlockCube.obj (2:1):
    /// kiri = peti dengan palang diagonal + pelat sudut, kanan = papan vertikal.
    /// </summary>
    public static Texture2D CreateBrickTexture(MapDefinition map)
    {
        var tex = new Texture2D(BlockWidth, BlockHeight, TextureFormat.RGBA32, true)
        {
            name = $"T_Brick_{map.ThemeKey}",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
        };

        int half = BlockWidth / 2;
        var px = new Color[BlockWidth * BlockHeight];
        Color outline = map.BrickColor * 0.38f;
        Color bodyDark = map.BrickColor * 0.80f;
        Color bodyMain = map.BrickColor;
        Color bodyLight = Color.Lerp(map.BrickColor, Color.white, 0.30f);
        Color trim = map.Id == MapId.SmallArena
            ? new Color(0.88f, 0.68f, 0.34f)  // perunggu/kuning pasir
            : new Color(0.76f, 0.88f, 0.96f); // baja beku

        for (int y = 0; y < BlockHeight; y++)
        for (int x = 0; x < BlockWidth; x++)
        {
            bool isSide = x >= half;
            float u = (x % half) / (float)half;
            float v = y / (float)BlockHeight;

            float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            float cornerDist = Mathf.Min(
                Mathf.Min(Vector2.Distance(new Vector2(u, v), new Vector2(0f, 0f)),
                          Vector2.Distance(new Vector2(u, v), new Vector2(1f, 0f))),
                Mathf.Min(Vector2.Distance(new Vector2(u, v), new Vector2(0f, 1f)),
                          Vector2.Distance(new Vector2(u, v), new Vector2(1f, 1f))));

            Color c;
            if (edge < 0.03f)
            {
                c = outline;
            }
            else if (cornerDist < 0.22f)
            {
                c = cornerDist > 0.19f ? outline : trim;
            }
            else if (edge < 0.13f)
            {
                c = edge > 0.11f ? outline : Color.Lerp(bodyMain, bodyLight, 0.5f);
            }
            else
            {
                // Papan vertikal
                float plank = (u * 4f) % 1f;
                float plankSeam = Mathf.Min(plank, 1f - plank);
                c = plankSeam < 0.05f ? outline : Color.Lerp(bodyDark, bodyMain, 0.45f + 0.45f * plank);

                // Palang diagonal di sisi kiri (muka peti)
                if (!isSide)
                {
                    float diag = Mathf.Abs(u - v);
                    if (diag < 0.10f) c = diag > 0.08f ? outline : Color.Lerp(bodyMain, bodyLight, 0.7f);
                }
            }

            c.a = 1f;
            px[y * BlockWidth + x] = c;
        }

        tex.SetPixels(px);
        tex.Apply(true, false);
        return tex;
    }

    static float CircleMask(float x, float y, float cx, float cy, float r)
    {
        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        return Mathf.Clamp01((r - d) / 0.008f);
    }

    static float CircleMaskRepeatU(float u, float v, float cu, float cv, float r, float aspect)
    {
        float du = Mathf.Abs(u - cu);
        if (du > 0.5f) du = 1f - du;
        du /= aspect;
        float dv = v - cv;
        float d = Mathf.Sqrt(du * du + dv * dv);
        return Mathf.Clamp01((r - d) / 0.01f);
    }

    static float DiamondMask(float x, float y, float cx, float cy, float r)
    {
        float d = Mathf.Abs(x - cx) + Mathf.Abs(y - cy);
        return Mathf.Clamp01((r - d) / 0.01f);
    }
}
