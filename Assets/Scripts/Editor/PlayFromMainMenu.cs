using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Tombol Play di editor selalu mulai dari Main Menu (seperti game hasil build), apa pun scene yang sedang dibuka.
/// Matikan lewat Tools → Bomberman → Play From Main Menu bila ingin langsung menguji scene yang terbuka.
/// </summary>
[InitializeOnLoad]
public static class PlayFromMainMenu
{
    const string MenuPath = "Tools/Bomberman/Play From Main Menu";
    const string PrefKey = "Bomberman.PlayFromMainMenu";
    const string ScenePath = "Assets/Scenes/MainMenu.unity";

    static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    static PlayFromMainMenu()
    {
        EditorApplication.delayCall += Apply;
        // Pasang ulang tepat sebelum masuk Play mode (aman walau delayCall belum sempat jalan).
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) Apply();
        };
    }

    static void Apply()
    {
        EditorSceneManager.playModeStartScene = Enabled ? AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) : null;
    }

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        Enabled = !Enabled;
        Apply();
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }
}
