using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Menu pause (Esc atau tombol HUD), memakai Time.timeScale = 0.</summary>
public class PauseMenu : MonoBehaviour
{
    public GameObject panel;
    public HelpPanel helpPanel;
    public string menuScene = "MainMenu";

    public bool IsPaused { get; private set; }

    void Start()
    {
        panel.SetActive(false);
        if (helpPanel != null) helpPanel.Hide();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (helpPanel != null && helpPanel.gameObject.activeSelf) helpPanel.Hide(); // Esc menutup bantuan dulu
            else if (IsPaused) Resume();
            else Pause();
        }

        if (IsPaused && helpPanel != null)
            panel.SetActive(!helpPanel.gameObject.activeSelf);
    }

    public void Pause()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsOver) return;
        IsPaused = true;
        Time.timeScale = 0f;
        panel.SetActive(true);
    }

    public void Resume()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        panel.SetActive(false);
        if (helpPanel != null) helpPanel.Hide();
    }

    public void OpenHelp()
    {
        if (helpPanel != null) helpPanel.Show();
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void BackToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(menuScene);
    }
}
