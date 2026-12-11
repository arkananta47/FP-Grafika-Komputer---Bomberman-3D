using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main menu: Start (pilih durasi pertandingan 2/3/5 menit lalu pindah ke scene game) dan Settings (panel pengaturan suara).
/// Judul bergoyang pelan; panel muncul dengan efek membesar.
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    [Tooltip("Nama scene permainan (harus ada di Build Settings).")]
    public string gameSceneName = "Game";

    [Header("Panel")]
    public CanvasGroup mainPanel;
    public CanvasGroup settingsPanel;
    public CanvasGroup timePanel;
    [Tooltip("Layar hitam untuk fade masuk/keluar.")]
    public CanvasGroup fade;

    [Header("Tombol")]
    public Button startButton;
    public Button settingsButton;
    public Button backButton;
    public Button twoMinutesButton;
    public Button threeMinutesButton;
    public Button fiveMinutesButton;
    public Button timeBackButton;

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
        // Buat panel pilih waktu saat runtime jika belum ada di scene (supaya scene lama tetap langsung jalan).
        if (timePanel == null) BuildRuntimeTimePanel();

        if (startButton != null) startButton.onClick.AddListener(OpenTimeSelect);
        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (backButton != null) backButton.onClick.AddListener(CloseSettings);
        if (twoMinutesButton != null) twoMinutesButton.onClick.AddListener(() => StartGameWithMinutes(2));
        if (threeMinutesButton != null) threeMinutesButton.onClick.AddListener(() => StartGameWithMinutes(3));
        if (fiveMinutesButton != null) fiveMinutesButton.onClick.AddListener(() => StartGameWithMinutes(5));
        if (timeBackButton != null) timeBackButton.onClick.AddListener(CloseTimeSelect);

        if (title != null) titleBase = title.anchoredPosition;
        Show(mainPanel, true);
        Show(settingsPanel, false);
        Show(timePanel, false);
    }

    void BuildRuntimeTimePanel()
    {
        if (settingsPanel == null || startButton == null) return;
        var go = Instantiate(settingsPanel.gameObject, settingsPanel.transform.parent);
        go.name = "TimePanel";
        if (fade != null) go.transform.SetSiblingIndex(fade.transform.GetSiblingIndex());
        timePanel = go.GetComponent<CanvasGroup>();

        var ribbon = go.transform.Find("Ribbon") as RectTransform;
        if (ribbon != null)
        {
            ribbon.sizeDelta = new Vector2(520f, ribbon.sizeDelta.y);
            var ribbonTitle = ribbon.GetComponentInChildren<TMP_Text>();
            if (ribbonTitle != null) ribbonTitle.text = "MATCH TIME";
        }

        var rows = go.transform.Find("Rows");
        if (rows != null)
        {
            for (int i = rows.childCount - 1; i >= 0; i--)
                Destroy(rows.GetChild(i).gameObject);

            var layout = rows.GetComponent<VerticalLayoutGroup>();
            if (layout != null)
            {
                layout.spacing = 18f;
                layout.childAlignment = TextAnchor.MiddleCenter;
                layout.childControlWidth = false;
                layout.childControlHeight = false;
                layout.childForceExpandWidth = false;
                layout.childForceExpandHeight = false;
            }

            twoMinutesButton = CloneChoiceButton(rows, "TwoMinButton", "2 MINUTES", new Color(1f, 0.8f, 0.2f));
            threeMinutesButton = CloneChoiceButton(rows, "ThreeMinButton", "3 MINUTES", new Color(0.36f, 0.72f, 1f));
            fiveMinutesButton = CloneChoiceButton(rows, "FiveMinButton", "5 MINUTES", new Color(1f, 0.4f, 0.32f));
        }

        var backTr = (backButton != null ? go.transform.Find(backButton.name) : null)
                     ?? go.transform.Find("BACKButton")
                     ?? go.transform.Find("BackButton");
        if (backTr != null) timeBackButton = backTr.GetComponent<Button>();
    }

    Button CloneChoiceButton(Transform parent, string objectName, string label, Color color)
    {
        var btnGo = Instantiate(startButton.gameObject, parent);
        btnGo.name = objectName;
        var rt = (RectTransform)btnGo.transform;
        rt.sizeDelta = new Vector2(400f, 84f);
        var img = btnGo.GetComponent<Image>();
        if (img != null) img.color = color;
        var txt = btnGo.GetComponentInChildren<TMP_Text>();
        if (txt != null)
        {
            txt.text = label;
            txt.fontSize = 44f;
            txt.fontSizeMax = 44f;
            txt.fontSizeMin = 22f;
        }
        return btnGo.GetComponent<Button>();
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
        // Escape / tombol batal menutup Settings atau pilihan waktu.
        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (settingsPanel != null && settingsPanel.interactable) CloseSettings();
            else if (timePanel != null && timePanel.interactable) CloseTimeSelect();
        }
    }

    public void OpenTimeSelect()
    {
        if (loading) return;
        if (timePanel == null)
        {
            StartGameWithMinutes(MatchConfig.DefaultMinutes);
            return;
        }
        Show(mainPanel, false);
        Show(timePanel, true);
        if (title != null) title.gameObject.SetActive(false);
        StartCoroutine(Pop(timePanel.transform));
        Select(threeMinutesButton != null ? threeMinutesButton : twoMinutesButton);
    }

    public void CloseTimeSelect()
    {
        Show(timePanel, false);
        Show(mainPanel, true);
        if (title != null) title.gameObject.SetActive(true);
        StartCoroutine(Pop(mainPanel.transform));
        Select(startButton);
    }

    public void StartGameWithMinutes(int minutes)
    {
        if (loading) return;
        MatchConfig.SetMinutes(minutes);
        StartGame();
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
        if (timePanel != null) timePanel.interactable = false;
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
