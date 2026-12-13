using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Membuat aset material default di Assets/Resources/VFX untuk shader glow power-up agar tidak di-strip saat build.
/// </summary>
[InitializeOnLoad]
public static class PowerUpGlowAssetsBuilder
{
    const string ResourceVfxDir = "Assets/Resources/VFX";

    static PowerUpGlowAssetsBuilder()
    {
        EditorApplication.delayCall += EnsureAssetsOnce;
    }

    static void EnsureAssetsOnce()
    {
        if (Application.isPlaying) return;
        string edgePath = $"{ResourceVfxDir}/M_PowerUpEdgeGlow.mat";
        string ringPath = $"{ResourceVfxDir}/M_PowerUpRingGlow.mat";
        if (File.Exists(edgePath) && File.Exists(ringPath)) return;
        BuildAssets();
    }

    [MenuItem("Tools/Bomberman/Build PowerUp Glow Assets")]
    public static void BuildAssets()
    {
        if (Application.isPlaying) return;
        Directory.CreateDirectory(ResourceVfxDir);

        EnsureMaterial($"{ResourceVfxDir}/M_PowerUpEdgeGlow.mat", PowerUpGlowUtility.EdgeGlowShaderName);
        EnsureMaterial($"{ResourceVfxDir}/M_PowerUpRingGlow.mat", PowerUpGlowUtility.RingGlowShaderName);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    static void EnsureMaterial(string path, string shaderName)
    {
        var shader = Shader.Find(shaderName);
        if (shader == null) return;

        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
        }
    }
}
