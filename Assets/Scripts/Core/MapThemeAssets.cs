using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Menyimpan & memuat tema visual (material lantai, sisi tanah, air, tembok, dan bata) untuk setiap map.
/// Memuat aset dari Resources/Maps/&lt;ThemeKey&gt; bila tersedia, dengan fallback prosedural otomatis.
/// </summary>
public sealed class MapThemeBundle
{
    public Material FloorMaterial;
    public Material GroundSideMaterial;
    public Material WaterMaterial;
    public Material WallMaterial;
    public Material BrickMaterial;
    public GameObject WallPrefab;
    public GameObject BrickPrefab;
}

public static class MapThemeAssets
{
    static readonly Dictionary<MapId, MapThemeBundle> RuntimeCache = new Dictionary<MapId, MapThemeBundle>();

    public static MapThemeBundle LoadTheme(MapDefinition map)
    {
        if (map == null || map.Id == MapId.ClassicIsland) return null;
        if (RuntimeCache.TryGetValue(map.Id, out var cached) && cached != null && cached.FloorMaterial != null)
            return cached;

        string folder = $"Maps/{map.ThemeKey}";
        var bundle = new MapThemeBundle
        {
            FloorMaterial = Resources.Load<Material>($"{folder}/M_Floor"),
            GroundSideMaterial = Resources.Load<Material>($"{folder}/M_GroundSide"),
            WaterMaterial = Resources.Load<Material>($"{folder}/M_Water"),
            WallMaterial = Resources.Load<Material>($"{folder}/M_Wall"),
            BrickMaterial = Resources.Load<Material>($"{folder}/M_Brick"),
            WallPrefab = Resources.Load<GameObject>($"{folder}/Wall"),
            BrickPrefab = Resources.Load<GameObject>($"{folder}/Brick"),
        };

        // Fallback prosedural jika aset editor belum di-build ke Resources.
        if (bundle.FloorMaterial == null)
            bundle.FloorMaterial = CreateLitMaterial($"M_Floor_{map.ThemeKey}", MapTextureUtility.CreateFloorTexture(map));
        if (bundle.GroundSideMaterial == null)
            bundle.GroundSideMaterial = CreateLitMaterial($"M_GroundSide_{map.ThemeKey}", MapTextureUtility.CreateGroundSideTexture(map));
        if (bundle.WallMaterial == null)
            bundle.WallMaterial = CreateLitMaterial($"M_Wall_{map.ThemeKey}", MapTextureUtility.CreateWallTexture(map));
        if (bundle.BrickMaterial == null)
            bundle.BrickMaterial = CreateLitMaterial($"M_Brick_{map.ThemeKey}", MapTextureUtility.CreateBrickTexture(map));
        if (bundle.WaterMaterial == null)
            bundle.WaterMaterial = CreateWaterMaterial(map);

        RuntimeCache[map.Id] = bundle;
        return bundle;
    }

    public static Material CreateLitMaterial(string name, Texture2D baseMap)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var mat = new Material(shader) { name = name };
        if (baseMap != null)
        {
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetTexture("_MainTex", baseMap);
        }
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_Smoothness", 0f);
        mat.SetFloat("_Metallic", 0f);
        return mat;
    }

    public static Material CreateWaterMaterial(MapDefinition map)
    {
        var shader = Shader.Find("Custom/ToonWater");
        if (shader == null) return null;
        var mat = new Material(shader) { name = $"M_Water_{map.ThemeKey}" };
        mat.SetColor("_ShallowColor", map.WaterShallowColor);
        mat.SetColor("_DeepColor", map.WaterDeepColor);
        mat.SetColor("_RippleColor", Color.Lerp(map.WaterShallowColor, Color.white, 0.7f));
        mat.SetColor("_FoamColor", Color.white);
        mat.SetFloat("_ColorBands", 2f);
        mat.SetFloat("_DepthDistance", 1f);
        mat.SetFloat("_FoamWidth", 0.18f);
        mat.SetFloat("_RingFadeDistance", 0.85f);
        mat.SetFloat("_RingSpacing", 0.55f);
        mat.SetFloat("_RingThickness", 0.15f);
        mat.SetFloat("_RippleScale", 1.4f);
        return mat;
    }
}
