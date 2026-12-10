using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main menu: Start (pindah ke scene game dengan fade) dan Settings (panel pengaturan suara).
/// Judul bergoyang pelan; panel muncul dengan efek membesar.
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    [Tooltip("Nama scene permainan (harus ada di Build Settings).")]
    public string gameSceneName = "Game";

    [Header("Panel")]
    public CanvasGroup mainPanel;
    public CanvasGroup settingsPanel;
    [Tooltip("Layar hitam untuk fade masuk/keluar.")]
    public CanvasGroup fade;

    [Header("Tombol")]
    public Button startButton;
    public Button settingsButton;
    public Button backButton;

    [Header("Animasi")]
    public RectTransform title;
    [Min(0f)] public float titleBob = 10f;
    [Min(0f)] public float titleTilt = 2f;
    [Min(0.01f)] public float fadeTime = 0.45f;
    [Min(0.01f)] public float popTime = 0.3f;

    Vector2 titleBase;
    bool loading;

    void Awake()
    {
        if (startButton != null) startButton.onClick.AddListener(StartGame);
        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (backButton != null) backButton.onClick.AddListener(CloseSettings);
        if (title != null) titleBase = title.anchoredPosition;
        Show(mainPanel, true);
        Show(settingsPanel, false);
    }

    void Start()
    {
        Select(startButton);
        if (fade != null) StartCoroutine(Fade(1f, 0f));
    }

    void Update()
    {
        if (title != null)
        {
            float t = Time.unscaledTime;
            title.anchoredPosition = titleBase + Vector2.up * (Mathf.Sin(t * 1.6f) * titleBob);
            title.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.1f) * titleTilt);
        }
        // Escape / tombol batal menutup Settings.
        if (settingsPanel != null && settingsPanel.interactable &&
            UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            CloseSettings();
    }

    public void StartGame()
    {
        if (loading) return;
        loading = true;
        StartCoroutine(LoadGame());
    }

    IEnumerator LoadGame()
    {
        if (mainPanel != null) mainPanel.interactable = false;
        if (fade != null) yield return Fade(0f, 1f);
        SceneManager.LoadScene(gameSceneName);
    }

    public void OpenSettings()
    {
        Show(mainPanel, false);
        Show(settingsPanel, true);
        if (title != null) title.gameObject.SetActive(false);
        foreach (var v in settingsPanel.GetComponentsInChildren<VolumeSlider>()) v.Refresh();
        StartCoroutine(Pop(settingsPanel.transform));
        Select(backButton);
    }

    public void CloseSettings()
    {
        Show(settingsPanel, false);
        Show(mainPanel, true);
        if (title != null) title.gameObject.SetActive(true);
        StartCoroutine(Pop(mainPanel.transform));
        Select(settingsButton);
    }

    static void Show(CanvasGroup g, bool on)
    {
        if (g == null) return;
        g.alpha = on ? 1f : 0f;
        g.interactable = on;
        g.blocksRaycasts = on;
    }

    static void Select(Button b)
    {
        if (b != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
    }

    IEnumerator Fade(float from, float to)
    {
        fade.blocksRaycasts = true;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            fade.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / fadeTime));
            yield return null;
        }
        fade.alpha = to;
        fade.blocksRaycasts = to > 0.01f;
    }

    /// <summary>Muncul membesar dengan sedikit melewati ukuran normal (ease-out back).</summary>
    IEnumerator Pop(Transform t)
    {
        for (float a = 0f; a < popTime; a += Time.unscaledDeltaTime)
        {
            t.localScale = Vector3.one * EaseOutBack(a / popTime, 0.85f);
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    public static float EaseOutBack(float k, float from)
    {
        k = Mathf.Clamp01(k) - 1f;
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float e = 1f + c3 * k * k * k + c1 * k * k;
        return Mathf.LerpUnclamped(from, 1f, e);
    }
}
