using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tombol pause (pojok kiri atas) + menu jeda: Resume, Restart, Main Menu, dan pengaturan volume.
/// Escape / P juga membuka-menutup jeda. Tombol disembunyikan setelah ronde selesai (layar Game Over).
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    public Button pauseButton;
    [Tooltip("Root menu jeda (diaktifkan saat dijeda).")]
    public GameObject panel;
    public CanvasGroup overlay;
    public RectTransform card;
    public Button resumeButton;
    public Button restartButton;
    public Button menuButton;
    public string menuSceneName = AudioManager.MenuSceneName;
    [Min(0.01f)] public float popTime = 0.3f;
    [Tooltip("Volume musik selama dijeda (relatif).")]
    [Range(0f, 1f)] public float pausedMusicVolume = 0.35f;

    GameOverUI gameOver;

    void Awake()
    {
        gameOver = FindAnyObjectByType<GameOverUI>();
        if (pauseButton != null) pauseButton.onClick.AddListener(Pause);
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        if (menuButton != null) menuButton.onClick.AddListener(MainMenu);
        if (panel != null) panel.SetActive(false);
    }

    void OnDestroy()
    {
        // Pindah scene saat dijeda: jangan biarkan waktu tetap berhenti.
        if (GamePause.IsPaused) GamePause.Set(false);
        AudioManager.SetMusicDuck(1f);
    }

    bool RoundOver => gameOver != null && gameOver.IsFinished;

    void Update()
    {
        if (pauseButton != null && pauseButton.gameObject.activeSelf == RoundOver)
            pauseButton.gameObject.SetActive(!RoundOver);

        var kb = Keyboard.current;
        if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
        {
            if (GamePause.IsPaused) Resume();
            else Pause();
        }
    }

    public void Pause()
    {
        if (GamePause.IsPaused || RoundOver) return;
        GamePause.Set(true);
        AudioManager.SetMusicDuck(pausedMusicVolume);
        if (panel != null) panel.SetActive(true);
        foreach (var v in panel.GetComponentsInChildren<VolumeSlider>(true)) v.Refresh();
        if (resumeButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
        StopAllCoroutines();
        StartCoroutine(Pop());
    }

    public void Resume()
    {
        if (!GamePause.IsPaused) return;
        GamePause.Set(false);
        AudioManager.SetMusicDuck(1f);
        if (panel != null) panel.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void Restart()
    {
        GamePause.Set(false);
        var scene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(scene.buildIndex >= 0 ? scene.buildIndex : 0);
    }

    public void MainMenu()
    {
        GamePause.Set(false);
        SceneManager.LoadScene(menuSceneName);
    }

    IEnumerator Pop()
    {
        for (float t = 0f; t < popTime; t += Time.unscaledDeltaTime)
        {
            if (overlay != null) overlay.alpha = Mathf.Clamp01(t / (popTime * 0.6f));
            if (card != null) card.localScale = Vector3.one * MainMenuUI.EaseOutBack(t / popTime, 0.6f);
            yield return null;
        }
        if (overlay != null) overlay.alpha = 1f;
        if (card != null) card.localScale = Vector3.one;
    }
}
