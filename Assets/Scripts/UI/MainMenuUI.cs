using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main menu: Start (pilih mode 1P vs AI / 2P lokal, durasi pertandingan 2/3/5 menit, dan difficulty AI untuk 1P)
/// dan Settings (panel pengaturan suara).
/// Judul bergoyang pelan; panel muncul dengan efek membesar.
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    [Tooltip("Nama scene permainan (harus ada di Build Settings).")]
    public string gameSceneName = "Game";

    [Header("Panel")]
    public CanvasGroup mainPanel;
    public CanvasGroup settingsPanel;
    public CanvasGroup modePanel;
    public CanvasGroup timePanel;
    public CanvasGroup difficultyPanel;
    [Tooltip("Layar hitam untuk fade masuk/keluar.")]
    public CanvasGroup fade;

    [Header("Tombol")]
    public Button startButton;
    public Button settingsButton;
    public Button backButton;
    public Button singlePlayerButton;
    public Button multiplayerButton;
    public Button modeBackButton;
    public Button twoMinutesButton;
    public Button threeMinutesButton;
    public Button fiveMinutesButton;
    public Button timeBackButton;
    public Button easyButton;
    public Button mediumButton;
    public Button hardButton;
    public Button difficultyBackButton;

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
        // Buat panel mode, waktu, & difficulty saat runtime jika belum ada di scene (supaya scene lama tetap langsung jalan).
        if (modePanel == null) BuildRuntimeModePanel();
        if (timePanel == null) BuildRuntimeTimePanel();
        if (difficultyPanel == null) BuildRuntimeDifficultyPanel();

        if (startButton != null) startButton.onClick.AddListener(OpenModeSelect);
        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (backButton != null) backButton.onClick.AddListener(CloseSettings);
        if (singlePlayerButton != null) singlePlayerButton.onClick.AddListener(() => SelectMode(GameMode.SinglePlayer));
        if (multiplayerButton != null) multiplayerButton.onClick.AddListener(() => SelectMode(GameMode.LocalMultiplayer));
        if (modeBackButton != null) modeBackButton.onClick.AddListener(CloseModeSelect);
        if (twoMinutesButton != null) twoMinutesButton.onClick.AddListener(() => SelectMinutes(2));
        if (threeMinutesButton != null) threeMinutesButton.onClick.AddListener(() => SelectMinutes(3));
        if (fiveMinutesButton != null) fiveMinutesButton.onClick.AddListener(() => SelectMinutes(5));
        if (timeBackButton != null) timeBackButton.onClick.AddListener(CloseTimeSelect);
        if (easyButton != null) easyButton.onClick.AddListener(() => StartGameWithDifficulty(AIDifficulty.Easy));
        if (mediumButton != null) mediumButton.onClick.AddListener(() => StartGameWithDifficulty(AIDifficulty.Medium));
        if (hardButton != null) hardButton.onClick.AddListener(() => StartGameWithDifficulty(AIDifficulty.Hard));
        if (difficultyBackButton != null) difficultyBackButton.onClick.AddListener(CloseDifficultySelect);

        if (title != null) titleBase = title.anchoredPosition;
        Show(mainPanel, true);
        Show(settingsPanel, false);
        Show(modePanel, false);
        Show(timePanel, false);
        Show(difficultyPanel, false);
    }

    void BuildRuntimeModePanel()
    {
        var buttons = BuildRuntimeChoicePanel(
            "ModePanel",
            "GAME MODE",
            new Color(0.36f, 0.72f, 1f),
            500f,
            out modePanel,
            out modeBackButton,
            ("SinglePlayerButton", "1 PLAYER (VS AI)", new Color(0.36f, 0.72f, 1f)),
            ("MultiplayerButton", "2 PLAYERS (LOCAL)", new Color(0.32f, 0.8f, 0.42f)));
        if (buttons == null) return;
        singlePlayerButton = buttons[0];
        multiplayerButton = buttons[1];

        foreach (var b in buttons)
        {
            if (b == null) continue;
            var rt = (RectTransform)b.transform;
            rt.sizeDelta = new Vector2(460f, 92f);
            var txt = b.GetComponentInChildren<TMP_Text>();
            if (txt != null)
            {
                txt.fontSize = 38f;
                txt.fontSizeMax = 38f;
                txt.fontSizeMin = 20f;
            }
        }

        var rows = modePanel != null ? modePanel.transform.Find("Rows") : null;
        if (rows != null)
        {
            var hintGo = new GameObject("ControlsHint", typeof(RectTransform));
            hintGo.layer = rows.gameObject.layer;
            var hintRt = (RectTransform)hintGo.transform;
            hintRt.SetParent(rows, false);
            hintRt.sizeDelta = new Vector2(680f, 44f);
            var hint = hintGo.AddComponent<TextMeshProUGUI>();
            var refTxt = startButton != null ? startButton.GetComponentInChildren<TMP_Text>() : null;
            if (refTxt != null) hint.font = refTxt.font;
            hint.text = "P1: WASD + SPACE   |   P2: ARROWS + ENTER";
            hint.fontSize = 24f;
            hint.fontStyle = FontStyles.Bold;
            hint.alignment = TextAlignmentOptions.Center;
            hint.textWrappingMode = TextWrappingModes.NoWrap;
            hint.color = new Color(0.14f, 0.12f, 0.2f, 0.85f);
            hint.raycastTarget = false;
        }
    }

    void BuildRuntimeTimePanel()
    {
        var buttons = BuildRuntimeChoicePanel(
            "TimePanel",
            "MATCH TIME",
            new Color(1f, 0.8f, 0.2f),
            520f,
            out timePanel,
            out timeBackButton,
            ("TwoMinButton", "2 MINUTES", new Color(1f, 0.8f, 0.2f)),
            ("ThreeMinButton", "3 MINUTES", new Color(0.36f, 0.72f, 1f)),
            ("FiveMinButton", "5 MINUTES", new Color(1f, 0.4f, 0.32f)));
        if (buttons == null) return;
        twoMinutesButton = buttons[0];
        threeMinutesButton = buttons[1];
        fiveMinutesButton = buttons[2];
    }

    void BuildRuntimeDifficultyPanel()
    {
        var buttons = BuildRuntimeChoicePanel(
            "DifficultyPanel",
            "AI DIFFICULTY",
            new Color(1f, 0.4f, 0.32f),
            540f,
            out difficultyPanel,
            out difficultyBackButton,
            ("EasyButton", "EASY", new Color(0.32f, 0.8f, 0.42f)),
            ("MediumButton", "MEDIUM", new Color(1f, 0.8f, 0.2f)),
            ("HardButton", "HARD", new Color(1f, 0.38f, 0.3f)));
        if (buttons == null) return;
        easyButton = buttons[0];
        mediumButton = buttons[1];
        hardButton = buttons[2];
    }

    Button[] BuildRuntimeChoicePanel(
        string panelName,
        string headerTitle,
        Color ribbonColor,
        float ribbonWidth,
        out CanvasGroup panelGroup,
        out Button panelBackButton,
        params (string objectName, string label, Color color)[] choices)
    {
        panelGroup = null;
        panelBackButton = null;
        if (settingsPanel == null || startButton == null) return null;

        var go = Instantiate(settingsPanel.gameObject, settingsPanel.transform.parent);
        go.name = panelName;
        if (fade != null) go.transform.SetSiblingIndex(fade.transform.GetSiblingIndex());
        panelGroup = go.GetComponent<CanvasGroup>();

        var ribbon = go.transform.Find("Ribbon") as RectTransform;
        if (ribbon != null)
        {
            ribbon.sizeDelta = new Vector2(ribbonWidth, ribbon.sizeDelta.y);
            var ribbonImg = ribbon.GetComponent<Image>();
            if (ribbonImg != null) ribbonImg.color = ribbonColor;
            var ribbonTitle = ribbon.GetComponentInChildren<TMP_Text>();
            if (ribbonTitle != null) ribbonTitle.text = headerTitle;
        }

        Button[] result = null;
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

            result = new Button[choices.Length];
            for (int i = 0; i < choices.Length; i++)
                result[i] = CloneChoiceButton(rows, choices[i].objectName, choices[i].label, choices[i].color);
        }

        var backTr = (backButton != null ? go.transform.Find(backButton.name) : null)
                     ?? go.transform.Find("BACKButton")
                     ?? go.transform.Find("BackButton");
        if (backTr != null) panelBackButton = backTr.GetComponent<Button>();
        return result;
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
        // Escape / tombol batal menutup Settings, pilihan difficulty, waktu, atau mode.
        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (settingsPanel != null && settingsPanel.interactable) CloseSettings();
            else if (difficultyPanel != null && difficultyPanel.interactable) CloseDifficultySelect();
            else if (timePanel != null && timePanel.interactable) CloseTimeSelect();
            else if (modePanel != null && modePanel.interactable) CloseModeSelect();
        }
    }

    public void OpenModeSelect()
    {
        if (loading) return;
        if (modePanel == null)
        {
            SelectMode(MatchConfig.DefaultMode);
            return;
        }
        Show(mainPanel, false);
        Show(timePanel, false);
        Show(difficultyPanel, false);
        Show(modePanel, true);
        if (title != null) title.gameObject.SetActive(false);
        StartCoroutine(Pop(modePanel.transform));
        Select(singlePlayerButton != null ? singlePlayerButton : multiplayerButton);
    }

    public void CloseModeSelect()
    {
        Show(modePanel, false);
        Show(mainPanel, true);
        if (title != null) title.gameObject.SetActive(true);
        StartCoroutine(Pop(mainPanel.transform));
        Select(startButton);
    }

    public void SelectMode(GameMode mode)
    {
        if (loading) return;
        MatchConfig.SetMode(mode);
        OpenTimeSelect();
    }

    public void OpenTimeSelect()
    {
        if (loading) return;
        if (timePanel == null)
        {
            SelectMinutes(MatchConfig.DefaultMinutes);
            return;
        }
        Show(mainPanel, false);
        Show(modePanel, false);
        Show(difficultyPanel, false);
        Show(timePanel, true);
        if (title != null) title.gameObject.SetActive(false);
        StartCoroutine(Pop(timePanel.transform));
        Select(threeMinutesButton != null ? threeMinutesButton : twoMinutesButton);
    }

    public void CloseTimeSelect()
    {
        Show(timePanel, false);
        if (modePanel != null)
        {
            Show(modePanel, true);
            StartCoroutine(Pop(modePanel.transform));
            Select(singlePlayerButton != null ? singlePlayerButton : multiplayerButton);
        }
        else
        {
            Show(mainPanel, true);
            if (title != null) title.gameObject.SetActive(true);
            StartCoroutine(Pop(mainPanel.transform));
            Select(startButton);
        }
    }

    public void SelectMinutes(int minutes)
    {
        if (loading) return;
        MatchConfig.SetMinutes(minutes);
        if (MatchConfig.IsMultiplayer)
            StartGame();
        else
            OpenDifficultySelect();
    }

    public void OpenDifficultySelect()
    {
        if (loading) return;
        if (difficultyPanel == null)
        {
            StartGameWithDifficulty(MatchConfig.DefaultDifficulty);
            return;
        }
        Show(mainPanel, false);
        Show(modePanel, false);
        Show(timePanel, false);
        Show(difficultyPanel, true);
        if (title != null) title.gameObject.SetActive(false);
        StartCoroutine(Pop(difficultyPanel.transform));
        Select(mediumButton != null ? mediumButton : easyButton);
    }

    public void CloseDifficultySelect()
    {
        Show(difficultyPanel, false);
        if (timePanel != null)
        {
            Show(timePanel, true);
            StartCoroutine(Pop(timePanel.transform));
            Select(threeMinutesButton != null ? threeMinutesButton : twoMinutesButton);
        }
        else
        {
            Show(mainPanel, true);
            if (title != null) title.gameObject.SetActive(true);
            StartCoroutine(Pop(mainPanel.transform));
            Select(startButton);
        }
    }

    public void StartGameWithMinutes(int minutes)
    {
        if (loading) return;
        MatchConfig.SetMinutes(minutes);
        StartGame();
    }

    public void StartGameWithDifficulty(AIDifficulty difficulty)
    {
        if (loading) return;
        MatchConfig.SetDifficulty(difficulty);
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
        if (modePanel != null) modePanel.interactable = false;
        if (timePanel != null) timePanel.interactable = false;
        if (difficultyPanel != null) difficultyPanel.interactable = false;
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
