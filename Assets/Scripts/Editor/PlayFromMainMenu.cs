using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>Khusus Editor: tombol Play selalu mulai dari scene pertama di Build Settings.</summary>
[InitializeOnLoad]
public static class PlayFromMainMenu
{
    static PlayFromMainMenu()
    {
        EditorApplication.delayCall += Apply;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) Apply();
        };
    }

    public static void Apply()
    {
        var scenes = EditorBuildSettings.scenes;
        if (scenes.Length == 0) return;
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenes[0].path);
    }
}
