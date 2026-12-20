using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Tombol-tombol di menu utama.</summary>
public class MainMenu : MonoBehaviour
{
    public string gameScene = "Game";
    public HelpPanel helpPanel;

    void Start()
    {
        Time.timeScale = 1f;
        if (helpPanel != null) helpPanel.Hide();
        AudioManager.PlayMusic(true);
    }

    public void PlayVsBot()
    {
        GameSettings.TwoPlayers = false;
        SceneManager.LoadScene(gameScene);
    }

    public void PlayTwoPlayers()
    {
        GameSettings.TwoPlayers = true;
        SceneManager.LoadScene(gameScene);
    }

    public void OpenHelp()
    {
        if (helpPanel != null) helpPanel.Show();
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
