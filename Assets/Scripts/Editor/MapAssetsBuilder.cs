using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Membuat aset tekstur, material, dan prefab untuk Map 2 (Small Arena) dan Map 3 (Large Arena)
/// ke Assets/Textures/Arena dan Assets/Resources/Maps.
/// Jalankan manual lewat Tools -> Bomberman -> Build Map Assets (atau otomatis saat belum ada).
/// </summary>
[InitializeOnLoad]
public static class MapAssetsBuilder
{
    const string TexDir = "Assets/Textures/Arena";
    const string ResRoot = "Assets/Resources/Maps";
    const string BaseWallPrefabPath = "Assets/Prefabs/Environment/Wall.prefab";
    const string BaseBrickPrefabPath = "Assets/Prefabs/Environment/Brick.prefab";
    const string BaseWaterMatPath = "Assets/Materials/M_Water.mat";

    static MapAssetsBuilder()
    {
        EditorApplication.delayCall += EnsureBuiltOnce;
    }

    static void EnsureBuiltOnce()
    {
        if (Application.isPlaying) return;
        string marker = $"{ResRoot}/LargeArctic/Brick.prefab";
        if (File.Exists(marker)) return;
        BuildAll();
    }

    [MenuItem("Tools/Bomberman/Build Map Assets")]
    public static void BuildAll()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("MapAssetsBuilder: keluar dari Play mode dulu.");
            return;
        }

        Directory.CreateDirectory(TexDir);
        Directory.CreateDirectory(ResRoot);

        BuildMapTheme(MapCatalog.Get(MapId.SmallArena));
        BuildMapTheme(MapCatalog.Get(MapId.LargeArena));

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("MapAssetsBuilder: tekstur, material, dan prefab untuk Map 2 & Map 3 selesai dibuat.");
    }

    static void BuildMapTheme(MapDefinition map)
    {
        string themeDir = $"{ResRoot}/{map.ThemeKey}";
        Directory.CreateDirectory(themeDir);

        var floorTex = SaveTexture($"{TexDir}/T_Floor_{map.ThemeKey}.png", MapTextureUtility.CreateFloorTexture(map), clampV: false);
        var sideTex = SaveTexture($"{TexDir}/T_GroundSide_{map.ThemeKey}.png", MapTextureUtility.CreateGroundSideTexture(map), clampV: true);
        var wallTex = SaveTexture($"{TexDir}/T_Wall_{map.ThemeKey}.png", MapTextureUtility.CreateWallTexture(map), clampV: false);
        var brickTex = SaveTexture($"{TexDir}/T_Brick_{map.ThemeKey}.png", MapTextureUtility.CreateBrickTexture(map), clampV: false);

        var floorMat = SaveLitMat($"{themeDir}/M_Floor.mat", floorTex);
        var sideMat = SaveLitMat($"{themeDir}/M_GroundSide.mat", sideTex);
        var wallMat = SaveLitMat($"{themeDir}/M_Wall.mat", wallTex);
        var brickMat = SaveLitMat($"{themeDir}/M_Brick.mat", brickTex);
        SaveWaterMat($"{themeDir}/M_Water.mat", map);

        // Keep floor material asset clean in case anything inspects it.
        EditorUtility.SetDirty(floorMat);
        EditorUtility.SetDirty(sideMat);

        SaveThemedPrefab(BaseWallPrefabPath, $"{themeDir}/Wall.prefab", wallMat, isBrick: false);
        SaveThemedPrefab(BaseBrickPrefabPath, $"{themeDir}/Brick.prefab", brickMat, isBrick: true);
    }

    static Texture2D SaveTexture(string path, Texture2D tex, bool clampV)
    {
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapModeU = TextureWrapMode.Repeat;
            ti.wrapModeV = clampV ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.anisoLevel = clampV ? 4 : 1;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material SaveLitMat(string path, Texture2D baseMap)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.SetTexture("_BaseMap", baseMap);
        mat.SetTexture("_MainTex", baseMap);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_Smoothness", 0f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Glossiness", 0f);
        mat.SetFloat("_GlossMapScale", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void SaveWaterMat(string path, MapDefinition map)
    {
        var baseWater = AssetDatabase.LoadAssetAtPath<Material>(BaseWaterMatPath);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            var shader = Shader.Find("Custom/ToonWater");
            mat = baseWater != null ? new Material(baseWater) : new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (baseWater != null)
        {
            mat.CopyPropertiesFromMaterial(baseWater);
        }

        mat.SetColor("_ShallowColor", map.WaterShallowColor);
        mat.SetColor("_DeepColor", map.WaterDeepColor);
        mat.SetColor("_RippleColor", Color.Lerp(map.WaterShallowColor, Color.white, 0.72f));
        mat.SetColor("_FoamColor", Color.white);
        EditorUtility.SetDirty(mat);
    }

    static void SaveThemedPrefab(string basePrefabPath, string destPath, Material mat, bool isBrick)
    {
        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(basePrefabPath);
        if (basePrefab == null) return;

        var root = PrefabUtility.LoadPrefabContents(basePrefabPath);
        var targetTransform = isBrick ? root.transform.Find("Visual") : root.transform;
        if (targetTransform != null && targetTransform.TryGetComponent<MeshRenderer>(out var mr))
            mr.sharedMaterial = mat;

        PrefabUtility.SaveAsPrefabAsset(root, destPath);
        PrefabUtility.UnloadPrefabContents(root);
    }
}
