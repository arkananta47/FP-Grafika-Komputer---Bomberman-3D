using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main menu: Start (pilih mode 1P vs AI / 2P lokal, jumlah pemain 2–4, map dengan validasi kapasitas,
/// durasi pertandingan 2/3/5 menit, dan difficulty AI) dan Settings (panel pengaturan suara).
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
    public CanvasGroup setupPanel;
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
    public Button player2Button;
    public Button player3Button;
    public Button player4Button;
    public Button mapPrevButton;
    public Button mapNextButton;
    public Button setupNextButton;
    public Button setupBackButton;
    public Button twoMinutesButton;
    public Button threeMinutesButton;
    public Button fiveMinutesButton;
    public Button timeBackButton;
    public Button easyButton;
    public Button mediumButton;
    public Button hardButton;
    public Button difficultyBackButton;

    [Header("Map Selection UI")]
    public Image mapPreviewImage;
    public GameObject mapLockedOverlay;
    public TMP_Text mapLockedBadgeText;
    public TMP_Text mapNameText;
    public TMP_Text mapCapacityText;
    public TMP_Text mapStatusText;
    public TMP_Text mapPageText;

    [Header("Animasi")]
    public RectTransform title;
    [Min(0f)] public float titleBob = 10f;
    [Min(0f)] public float titleTilt = 2f;
    [Min(0.01f)] public float fadeTime = 0.45f;
    [Min(0.01f)] public float popTime = 0.3f;

    static readonly Color ActiveChoiceColor = new Color(0.32f, 0.8f, 0.42f);
    static readonly Color NormalChoiceColor = new Color(0.36f, 0.72f, 1f);
    static readonly Color LockedChoiceColor = new Color(0.62f, 0.62f, 0.66f);
    static readonly Color NextReadyColor = new Color(0.32f, 0.8f, 0.42f);
    static readonly Color YellowColor = new Color(1f, 0.8f, 0.2f);
    static readonly Color RedColor = new Color(0.86f, 0.22f, 0.18f);
    static readonly Color InkColor = new Color(0.12f, 0.10f, 0.18f);
    static readonly Color ValidInfoColor = new Color(0.10f, 0.48f, 0.22f);
    static readonly Color WarnInfoColor = new Color(0.68f, 0.38f, 0.04f);

    Vector2 titleBase;
    bool loading;
    int pendingPlayerCount = MatchConfig.DefaultPlayerCount;
    int browsedMapIndex;
    string tempValidationWarning;

    void Awake()
    {
        // Buat panel mode, map & players, waktu, & difficulty saat runtime jika belum ada di scene.
        if (modePanel == null) BuildRuntimeModePanel();
        if (setupPanel == null) BuildRuntimeSetupPanel();
        if (timePanel == null) BuildRuntimeTimePanel();
        if (difficultyPanel == null) BuildRuntimeDifficultyPanel();

        pendingPlayerCount = Mathf.Clamp(MatchConfig.SelectedPlayerCount, MatchConfig.MinPlayerCount, MatchConfig.MaxPlayerCount);
        browsedMapIndex = MatchConfig.SelectedMapDefinition != null ? MatchConfig.SelectedMapDefinition.Index : 0;

        if (startButton != null) startButton.onClick.AddListener(OpenModeSelect);
        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (backButton != null) backButton.onClick.AddListener(CloseSettings);
        if (singlePlayerButton != null) singlePlayerButton.onClick.AddListener(() => SelectMode(GameMode.SinglePlayer));
        if (multiplayerButton != null) multiplayerButton.onClick.AddListener(() => SelectMode(GameMode.LocalMultiplayer));
        if (modeBackButton != null) modeBackButton.onClick.AddListener(CloseModeSelect);
        if (player2Button != null) player2Button.onClick.AddListener(() => TrySelectPlayerCount(2));
        if (player3Button != null) player3Button.onClick.AddListener(() => TrySelectPlayerCount(3));
        if (player4Button != null) player4Button.onClick.AddListener(() => TrySelectPlayerCount(4));
        if (mapPrevButton != null) mapPrevButton.onClick.AddListener(() => CycleMap(-1));
        if (mapNextButton != null) mapNextButton.onClick.AddListener(() => CycleMap(1));
        if (setupNextButton != null) setupNextButton.onClick.AddListener(ConfirmMapSetup);
        if (setupBackButton != null) setupBackButton.onClick.AddListener(CloseSetupSelect);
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
        Show(setupPanel, false);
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

    void BuildRuntimeSetupPanel()
    {
        if (settingsPanel == null || startButton == null) return;

        var go = Instantiate(settingsPanel.gameObject, settingsPanel.transform.parent);
        go.name = "SetupPanel";
        if (fade != null) go.transform.SetSiblingIndex(fade.transform.GetSiblingIndex());
        setupPanel = go.GetComponent<CanvasGroup>();

        var panelRt = (RectTransform)go.transform;
        panelRt.anchoredPosition = new Vector2(0f, -15f);
        panelRt.sizeDelta = new Vector2(940f, 716f);

        var ribbon = go.transform.Find("Ribbon") as RectTransform;
        if (ribbon != null)
        {
            ribbon.sizeDelta = new Vector2(560f, 96f);
            ribbon.anchoredPosition = new Vector2(0f, 44f);
            var ribbonImg = ribbon.GetComponent<Image>();
            if (ribbonImg != null) ribbonImg.color = NormalChoiceColor;
            var ribbonTitle = ribbon.GetComponentInChildren<TMP_Text>();
            if (ribbonTitle != null) ribbonTitle.text = "MAP & PLAYERS";
        }

        var oldBackTr = (backButton != null ? go.transform.Find(backButton.name) : null)
                        ?? go.transform.Find("BACKButton")
                        ?? go.transform.Find("BackButton");
        if (oldBackTr != null) Destroy(oldBackTr.gameObject);

        var refBtnTxt = startButton.GetComponentInChildren<TMP_Text>();
        var font = refBtnTxt != null ? refBtnTxt.font : TMP_Settings.defaultFontAsset;
        var outlinedMat = refBtnTxt != null ? refBtnTxt.fontSharedMaterial : null;
        var panelSprite = go.GetComponent<Image>() != null ? go.GetComponent<Image>().sprite : null;

        var rows = go.transform.Find("Rows") as RectTransform;
        if (rows != null)
        {
            for (int i = rows.childCount - 1; i >= 0; i--)
                Destroy(rows.GetChild(i).gameObject);

            rows.offsetMin = new Vector2(54f, 142f);
            rows.offsetMax = new Vector2(-54f, -72f);

            var vlg = rows.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.spacing = 12f;
                vlg.childAlignment = TextAnchor.MiddleCenter;
                vlg.childControlWidth = false;
                vlg.childControlHeight = false;
                vlg.childForceExpandWidth = false;
                vlg.childForceExpandHeight = false;
            }

            // 1. Pilihan Jumlah Pemain (2, 3, 4 — default 2)
            var playerRow = NewUiRect("PlayerCountRow", rows, new Vector2(820f, 68f));
            var pHlg = playerRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            pHlg.spacing = 14f;
            pHlg.childAlignment = TextAnchor.MiddleCenter;
            pHlg.childControlWidth = pHlg.childControlHeight = false;
            pHlg.childForceExpandWidth = pHlg.childForceExpandHeight = false;

            var pLabelRt = NewUiRect("PlayersLabel", playerRow, new Vector2(150f, 54f));
            var pLabel = AddTmpText(pLabelRt, font, null, "PLAYERS", 28f, TextAlignmentOptions.MidlineRight, InkColor);
            pLabel.fontStyle = FontStyles.Bold;

            player2Button = CloneCompactButton(playerRow, "Player2Button", "2 PLAYERS", ActiveChoiceColor, new Vector2(185f, 62f), 26f);
            player3Button = CloneCompactButton(playerRow, "Player3Button", "3 PLAYERS", NormalChoiceColor, new Vector2(185f, 62f), 26f);
            player4Button = CloneCompactButton(playerRow, "Player4Button", "4 PLAYERS", NormalChoiceColor, new Vector2(185f, 62f), 26f);

            // 2. Map Carousel (< Preview >)
            var carouselRow = NewUiRect("MapCarouselRow", rows, new Vector2(820f, 270f));
            var cHlg = carouselRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            cHlg.spacing = 18f;
            cHlg.childAlignment = TextAnchor.MiddleCenter;
            cHlg.childControlWidth = cHlg.childControlHeight = false;
            cHlg.childForceExpandWidth = cHlg.childForceExpandHeight = false;

            mapPrevButton = CloneCompactButton(carouselRow, "MapPrevButton", "<", YellowColor, new Vector2(84f, 124f), 54f);

            var frameRt = NewUiRect("PreviewFrame", carouselRow, new Vector2(440f, 270f));
            var frameImg = frameRt.gameObject.AddComponent<Image>();
            frameImg.sprite = panelSprite;
            frameImg.type = Image.Type.Sliced;
            frameImg.pixelsPerUnitMultiplier = 0.8f;
            frameImg.color = InkColor;
            var frameShadow = frameRt.gameObject.AddComponent<Shadow>();
            frameShadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            frameShadow.effectDistance = new Vector2(0f, -6f);

            var previewRt = NewUiRect("MapPreview", frameRt, Vector2.zero);
            previewRt.anchorMin = Vector2.zero;
            previewRt.anchorMax = Vector2.one;
            previewRt.offsetMin = new Vector2(10f, 10f);
            previewRt.offsetMax = new Vector2(-10f, -10f);
            mapPreviewImage = previewRt.gameObject.AddComponent<Image>();
            mapPreviewImage.preserveAspect = true;
            mapPreviewImage.raycastTarget = false;

            var lockRt = NewUiRect("LockedOverlay", previewRt, Vector2.zero);
            lockRt.anchorMin = Vector2.zero;
            lockRt.anchorMax = Vector2.one;
            lockRt.offsetMin = lockRt.offsetMax = Vector2.zero;
            var lockBg = lockRt.gameObject.AddComponent<Image>();
            lockBg.color = new Color(0.05f, 0.05f, 0.10f, 0.72f);
            lockBg.raycastTarget = false;
            mapLockedOverlay = lockRt.gameObject;

            var badgeRt = NewUiRect("LockBadge", lockRt, new Vector2(360f, 64f));
            var badgeImg = badgeRt.gameObject.AddComponent<Image>();
            badgeImg.sprite = panelSprite;
            badgeImg.type = Image.Type.Sliced;
            badgeImg.pixelsPerUnitMultiplier = 1f;
            badgeImg.color = RedColor;
            badgeImg.raycastTarget = false;

            var badgeTxtRt = NewUiRect("Label", badgeRt, Vector2.zero);
            badgeTxtRt.anchorMin = Vector2.zero;
            badgeTxtRt.anchorMax = Vector2.one;
            badgeTxtRt.offsetMin = new Vector2(12f, 6f);
            badgeTxtRt.offsetMax = new Vector2(-12f, -6f);
            mapLockedBadgeText = AddTmpText(badgeTxtRt, font, outlinedMat, "LOCKED • MAX 2 PLAYERS", 24f, TextAlignmentOptions.Center, Color.white);
            mapLockedBadgeText.enableAutoSizing = true;
            mapLockedBadgeText.fontSizeMin = 14f;
            mapLockedBadgeText.fontSizeMax = 24f;
            mapLockedOverlay.SetActive(false);

            mapNextButton = CloneCompactButton(carouselRow, "MapNextButton", ">", YellowColor, new Vector2(84f, 124f), 54f);

            // 3. Info Map (Nama, Kapasitas & Ukuran, Indikator Halaman)
            var infoBox = NewUiRect("MapInfoBox", rows, new Vector2(780f, 82f));
            var iVlg = infoBox.gameObject.AddComponent<VerticalLayoutGroup>();
            iVlg.spacing = 2f;
            iVlg.childAlignment = TextAnchor.MiddleCenter;
            iVlg.childControlWidth = iVlg.childControlHeight = false;
            iVlg.childForceExpandWidth = iVlg.childForceExpandHeight = false;

            var nameRt = NewUiRect("MapName", infoBox, new Vector2(760f, 34f));
            mapNameText = AddTmpText(nameRt, font, outlinedMat, "MAP 1: CLASSIC ISLAND", 30f, TextAlignmentOptions.Center, Color.white);
            mapNameText.enableAutoSizing = true;
            mapNameText.fontSizeMin = 18f;
            mapNameText.fontSizeMax = 30f;

            var capRt = NewUiRect("MapCapacity", infoBox, new Vector2(760f, 24f));
            mapCapacityText = AddTmpText(capRt, font, null, "CAPACITY: 2-4 PLAYERS  |  13x11 • STANDARD", 20f, TextAlignmentOptions.Center, InkColor);
            mapCapacityText.fontStyle = FontStyles.Bold;

            var pageRt = NewUiRect("MapPage", infoBox, new Vector2(760f, 20f));
            mapPageText = AddTmpText(pageRt, font, null, "1 / 3", 18f, TextAlignmentOptions.Center, new Color(0.28f, 0.25f, 0.36f));
            mapPageText.fontStyle = FontStyles.Bold;

            // 4. Banner Status Validasi
            var statusRt = NewUiRect("MapStatus", rows, new Vector2(780f, 40f));
            mapStatusText = AddTmpText(statusRt, font, null, "", 20f, TextAlignmentOptions.Center, ValidInfoColor);
            mapStatusText.fontStyle = FontStyles.Bold;
            mapStatusText.textWrappingMode = TextWrappingModes.Normal;
            mapStatusText.enableAutoSizing = true;
            mapStatusText.fontSizeMin = 14f;
            mapStatusText.fontSizeMax = 20f;
        }

        // Tombol Bawah: BACK dan NEXT
        var bottomRow = NewUiRect("BottomButtons", panelRt, new Vector2(620f, 90f));
        bottomRow.anchorMin = bottomRow.anchorMax = new Vector2(0.5f, 0f);
        bottomRow.pivot = new Vector2(0.5f, 0.5f);
        bottomRow.anchoredPosition = new Vector2(0f, 68f);
        var bHlg = bottomRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        bHlg.spacing = 32f;
        bHlg.childAlignment = TextAnchor.MiddleCenter;
        bHlg.childControlWidth = bHlg.childControlHeight = false;
        bHlg.childForceExpandWidth = bHlg.childForceExpandHeight = false;

        setupBackButton = CloneCompactButton(bottomRow, "SetupBackButton", "BACK", YellowColor, new Vector2(240f, 82f), 42f);
        setupNextButton = CloneCompactButton(bottomRow, "SetupNextButton", "NEXT", NextReadyColor, new Vector2(280f, 82f), 42f);
    }

    Button CloneCompactButton(Transform parent, string objectName, string label, Color color, Vector2 size, float fontSize)
    {
        var btnGo = Instantiate(startButton.gameObject, parent);
        btnGo.name = objectName;
        var rt = (RectTransform)btnGo.transform;
        rt.sizeDelta = size;
        var img = btnGo.GetComponent<Image>();
        if (img != null) img.color = color;
        var txt = btnGo.GetComponentInChildren<TMP_Text>();
        if (txt != null)
        {
            txt.text = label;
            txt.fontSize = fontSize;
            txt.fontSizeMax = fontSize;
            txt.fontSizeMin = Mathf.Min(14f, fontSize * 0.6f);
        }
        return btnGo.GetComponent<Button>();
    }

    static RectTransform NewUiRect(string name, Transform parent, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = size;
        return rt;
    }

    static TMP_Text AddTmpText(RectTransform rt, TMP_FontAsset font, Material mat, string value, float size,
                               TextAlignmentOptions align, Color color)
    {
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        if (mat != null) t.fontSharedMaterial = mat;
        t.text = value;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = color;
        t.raycastTarget = false;
        return t;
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
        // Escape / tombol batal menutup Settings, pilihan difficulty, waktu, map & players, atau mode.
        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (settingsPanel != null && settingsPanel.interactable) CloseSettings();
            else if (difficultyPanel != null && difficultyPanel.interactable) CloseDifficultySelect();
            else if (timePanel != null && timePanel.interactable) CloseTimeSelect();
            else if (setupPanel != null && setupPanel.interactable) CloseSetupSelect();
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
        Show(setupPanel, false);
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
        OpenSetupSelect();
    }

    public void OpenSetupSelect()
    {
        if (loading) return;
        if (setupPanel == null)
        {
            OpenTimeSelect();
            return;
        }
        tempValidationWarning = null;
        pendingPlayerCount = Mathf.Clamp(MatchConfig.SelectedPlayerCount, MatchConfig.MinPlayerCount, MatchConfig.MaxPlayerCount);
        browsedMapIndex = MatchConfig.SelectedMapDefinition != null ? MatchConfig.SelectedMapDefinition.Index : 0;

        Show(mainPanel, false);
        Show(modePanel, false);
        Show(timePanel, false);
        Show(difficultyPanel, false);
        Show(setupPanel, true);
        if (title != null) title.gameObject.SetActive(false);
        RefreshSetupUI();
        StartCoroutine(Pop(setupPanel.transform));
        Select(player2Button != null ? player2Button : mapNextButton);
    }

    public void CloseSetupSelect()
    {
        Show(setupPanel, false);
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

    public void TrySelectPlayerCount(int count)
    {
        if (loading) return;
        int clamped = Mathf.Clamp(count, MatchConfig.MinPlayerCount, MatchConfig.MaxPlayerCount);
        var currentMap = MapCatalog.GetByIndex(browsedMapIndex);

        // Jika Map 2 (Small Arena) sedang dipilih, jumlah pemain maksimal 2.
        if (currentMap != null && !currentMap.SupportsPlayerCount(clamped))
        {
            tempValidationWarning = $"Cannot set {clamped} players: {currentMap.DisplayName} allows max {currentMap.MaxPlayers} players! Switch map first.";
            RefreshSetupUI();
            return;
        }

        tempValidationWarning = null;
        pendingPlayerCount = clamped;
        MatchConfig.SetPlayerCount(clamped);
        RefreshSetupUI();
    }

    public void CycleMap(int delta)
    {
        if (loading) return;
        tempValidationWarning = null;
        int count = MapCatalog.Count;
        browsedMapIndex = ((browsedMapIndex + delta) % count + count) % count;

        var map = MapCatalog.GetByIndex(browsedMapIndex);
        if (map != null && map.SupportsPlayerCount(pendingPlayerCount))
            MatchConfig.SetMap(map.Id);

        RefreshSetupUI();
    }

    public void ConfirmMapSetup()
    {
        if (loading) return;
        var map = MapCatalog.GetByIndex(browsedMapIndex);
        if (map == null || !map.SupportsPlayerCount(pendingPlayerCount))
        {
            tempValidationWarning = map != null
                ? map.GetUnavailableReason(pendingPlayerCount)
                : "Selected map is unavailable for this player count.";
            RefreshSetupUI();
            return;
        }

        MatchConfig.SetPlayerCount(pendingPlayerCount);
        MatchConfig.SetMap(map.Id);
        OpenTimeSelect();
    }

    void RefreshSetupUI()
    {
        var map = MapCatalog.GetByIndex(browsedMapIndex);
        if (map == null) return;

        bool mapSupportsCount = map.SupportsPlayerCount(pendingPlayerCount);
        bool maxTwoLocked = map.MaxPlayers < 3;

        UpdatePlayerCountButton(player2Button, 2, pendingPlayerCount == 2, locked: false);
        UpdatePlayerCountButton(player3Button, 3, pendingPlayerCount == 3, locked: maxTwoLocked);
        UpdatePlayerCountButton(player4Button, 4, pendingPlayerCount == 4, locked: maxTwoLocked);

        if (mapPreviewImage != null)
        {
            mapPreviewImage.sprite = MapPreviewRenderer.GetPreview(map, pendingPlayerCount);
            mapPreviewImage.color = mapSupportsCount ? Color.white : new Color(0.55f, 0.55f, 0.62f, 1f);
        }

        if (mapLockedOverlay != null)
            mapLockedOverlay.SetActive(!mapSupportsCount);

        if (mapLockedBadgeText != null && !mapSupportsCount)
            mapLockedBadgeText.text = $"UNAVAILABLE • MAX {map.MaxPlayers} PLAYERS";

        if (mapNameText != null)
            mapNameText.text = map.DisplayName;

        if (mapCapacityText != null)
            mapCapacityText.text = $"CAPACITY: {map.CapacityLabel}   |   {map.ShapeLabel}";

        if (mapPageText != null)
        {
            var dots = new System.Text.StringBuilder();
            for (int i = 0; i < MapCatalog.Count; i++)
                dots.Append(i == browsedMapIndex ? "[O] " : " o  ");
            dots.Append($"({browsedMapIndex + 1}/{MapCatalog.Count})");
            mapPageText.text = dots.ToString();
        }

        if (mapStatusText != null)
        {
            if (!string.IsNullOrEmpty(tempValidationWarning))
            {
                mapStatusText.text = tempValidationWarning;
                mapStatusText.color = RedColor;
            }
            else if (!mapSupportsCount)
            {
                mapStatusText.text = $"Unavailable for {pendingPlayerCount} players! {map.DisplayName} supports max {map.MaxPlayers} players.";
                mapStatusText.color = RedColor;
            }
            else if (map.MaxPlayers == 2)
            {
                mapStatusText.text = $"{map.DisplayName} active (Max 2 players). Switch map for 3-4 players.";
                mapStatusText.color = WarnInfoColor;
            }
            else
            {
                mapStatusText.text = $"Ready: {pendingPlayerCount} players on {map.DisplayName} ({map.Subtitle}).";
                mapStatusText.color = ValidInfoColor;
            }
        }

        if (setupNextButton != null)
        {
            setupNextButton.interactable = mapSupportsCount;
            var img = setupNextButton.GetComponent<Image>();
            if (img != null) img.color = mapSupportsCount ? NextReadyColor : LockedChoiceColor;
        }
    }

    static void UpdatePlayerCountButton(Button btn, int count, bool selected, bool locked)
    {
        if (btn == null) return;
        var img = btn.GetComponent<Image>();
        if (img != null)
            img.color = selected ? ActiveChoiceColor : locked ? LockedChoiceColor : NormalChoiceColor;
        var txt = btn.GetComponentInChildren<TMP_Text>();
        if (txt != null)
            txt.text = locked ? $"{count} (MAX 2)" : $"{count} PLAYERS";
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
        Show(setupPanel, false);
        Show(difficultyPanel, false);
        Show(timePanel, true);
        if (title != null) title.gameObject.SetActive(false);
        StartCoroutine(Pop(timePanel.transform));
        Select(threeMinutesButton != null ? threeMinutesButton : twoMinutesButton);
    }

    public void CloseTimeSelect()
    {
        Show(timePanel, false);
        if (setupPanel != null)
        {
            Show(setupPanel, true);
            RefreshSetupUI();
            StartCoroutine(Pop(setupPanel.transform));
            Select(setupNextButton != null && setupNextButton.interactable ? setupNextButton : player2Button);
        }
        else if (modePanel != null)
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
        bool hasAI = !MatchConfig.IsMultiplayer || MatchConfig.SelectedPlayerCount > 2;
        if (!hasAI)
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
        Show(setupPanel, false);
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
        if (setupPanel != null) setupPanel.interactable = false;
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
