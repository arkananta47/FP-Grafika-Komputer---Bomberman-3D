using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Membuat Main Menu (scene baru), layar Game Over, dan aset audionya. Gaya sama dengan HUD: panel bergaris tepi
/// tebal, teks putih ber-outline gelap, warna kuning/biru/merah.
/// Menu:
/// - Tools → Bomberman → Build Main Menu: scene Assets/Scenes/MainMenu.unity (latar 3D arena berputar) +
///   Build Settings (MainMenu, Game).
/// - Tools → Bomberman → Build Game Over UI: mengganti objek "GameOverUI" di scene aktif + memasang GameSfx.
/// - Tools → Bomberman → Build Audio Library: Resources/AudioLibrary.asset dari Assets/Audio.
/// </summary>
public static partial class HudBuilder
{
    const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    const string GameScenePath = "Assets/Scenes/Game.unity";
    const string KnobPath = Dir + "/UI_Knob.png";
    const string TitleMatPath = Dir + "/Menu_Title_Outline.mat";
    const string AudioLibraryPath = "Assets/Resources/AudioLibrary.asset";

    static readonly Color Yellow = new Color(1f, 0.8f, 0.2f);
    static readonly Color Blue = new Color(0.36f, 0.72f, 1f);
    static readonly Color Red = new Color(1f, 0.4f, 0.32f);
    static readonly Color Cream = new Color(1f, 0.96f, 0.86f);

    // ------------------------------------------------------------------ Audio

    [MenuItem("Tools/Bomberman/Build Audio Library")]
    public static AudioLibrary BuildAudioLibrary()
    {
        Directory.CreateDirectory("Assets/Resources");
        var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(AudioLibraryPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<AudioLibrary>();
            AssetDatabase.CreateAsset(lib, AudioLibraryPath);
        }
        lib.menuMusic = Clip("Music/Music_Menu", music: true);
        lib.gameMusic = Clip("Music/Music_Game", music: true);
        lib.click = Clip("SFX/SFX_Click");
        lib.bombPlace = Clip("SFX/SFX_BombPlace");
        lib.explosion = Clip("SFX/SFX_Explosion");
        lib.powerUp = Clip("SFX/SFX_PowerUp");
        lib.death = Clip("SFX/SFX_Death");
        lib.win = Clip("SFX/Jingle_Win");
        lib.lose = Clip("SFX/Jingle_Lose");
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        return lib;
    }

    static AudioClip Clip(string name, bool music = false)
    {
        string path = "Assets/Audio/" + name + ".wav";
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
        {
            Debug.LogWarning("HudBuilder: klip tidak ditemukan: " + path);
            return null;
        }
        var s = importer.defaultSampleSettings;
        s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = music ? 0.6f : 0.8f;
        importer.defaultSampleSettings = s;
        importer.forceToMono = true;
        importer.loadInBackground = music;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    // ------------------------------------------------------------------ Main Menu

    [MenuItem("Tools/Bomberman/Build Main Menu")]
    public static void BuildMainMenu()
    {
        if (Application.isPlaying) { Debug.LogWarning("HudBuilder: keluar dari Play mode dulu."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        BuildAudioLibrary();
        var ui = LoadUiAssets();
        if (ui.Font == null) return;

        var game = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        var menu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(menu); // RenderSettings di bawah ditulis ke scene aktif.

        // Latar 3D: salinan arena, cahaya, dan kedua karakter (tanpa kontrol).
        CopyToScene("Arena", menu);
        CopyToScene("Directional Light", menu);
        CopyToScene("EventSystem", menu);
        var arena = Object.FindAnyObjectByType<ArenaGenerator>();
        var corners = arena.GetSpawnCorners();
        PlaceCharacter(PlayerPrefabPath, menu, arena.GridToWorld(corners[0]), 200f);
        PlaceCharacter(EnemyPrefabPath, menu, arena.GridToWorld(corners[3]), 20f);

        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(MenuCameraOrbit));
        camGo.tag = "MainCamera";
        SceneManager.MoveGameObjectToScene(camGo, menu);
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.45f, 0.78f, 0.98f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.75f, 0.85f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.6f, 0.65f, 0.7f);
        RenderSettings.ambientGroundColor = new Color(0.35f, 0.33f, 0.3f);
        cam.fieldOfView = 35f;
        cam.farClipPlane = 200f;
        var orbit = camGo.GetComponent<MenuCameraOrbit>();
        orbit.center = arena.transform.position;
        orbit.distance = 25f;
        orbit.pitch = 36f;
        orbit.lookOffsetY = 2.2f;

        BuildMenuCanvas(menu, ui);

        EditorSceneManager.SaveScene(menu, MenuScenePath);
        EditorSceneManager.CloseScene(menu, true);
        EditorSceneManager.SetActiveScene(game);

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true),
        };
        Debug.Log("HudBuilder: Main Menu dibuat di " + MenuScenePath + " (Build Settings: MainMenu, Game).");
    }

    static void CopyToScene(string name, Scene scene)
    {
        var src = GameObject.Find(name);
        if (src == null) { Debug.LogWarning("HudBuilder: objek tidak ditemukan: " + name); return; }
        var copy = Object.Instantiate(src);
        copy.name = name;
        SceneManager.MoveGameObjectToScene(copy, scene);
    }

    static void PlaceCharacter(string prefabPath, Scene scene, Vector3 pos, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        // Hanya pajangan: matikan kontrol & AI supaya tidak bergerak / menaruh bom.
        foreach (var b in go.GetComponents<MonoBehaviour>())
            if (b is PlayerInputController || b is EnemyAIController || b is BombPlacer) b.enabled = false;
    }

    struct UiAssets
    {
        public Sprite Panel, Badge, Disk, Knob, PlayerPortrait, EnemyPortrait;
        public TMP_FontAsset Font;
        public Material TextMat, TitleMat;
    }

    static UiAssets LoadUiAssets()
    {
        var ui = new UiAssets
        {
            Panel = AssetDatabase.LoadAssetAtPath<Sprite>(PanelPath),
            Badge = AssetDatabase.LoadAssetAtPath<Sprite>(BadgePath),
            Disk = AssetDatabase.LoadAssetAtPath<Sprite>(DiskPath),
            Knob = SaveSprite(KnobPath, DrawKnob(), Vector4.zero),
            PlayerPortrait = AssetDatabase.LoadAssetAtPath<Sprite>(PlayerPortraitPath),
            EnemyPortrait = AssetDatabase.LoadAssetAtPath<Sprite>(EnemyPortraitPath),
            Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath),
        };
        if (ui.Font == null) ui.Font = TMP_Settings.defaultFontAsset;
        if (ui.Font == null) { Debug.LogError("HudBuilder: font TMP tidak ditemukan."); return ui; }
        if (ui.Badge == null || ui.Disk == null)
            Debug.LogWarning("HudBuilder: sprite HUD belum ada; jalankan Build HUD dulu.");
        ui.TextMat = MakeTextMaterial(ui.Font);
        ui.TitleMat = MakeTitleMaterial(ui.Font);
        return ui;
    }

    static Material MakeTitleMaterial(TMP_FontAsset font)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(TitleMatPath);
        if (mat == null)
        {
            mat = new Material(font.material);
            AssetDatabase.CreateAsset(mat, TitleMatPath);
        }
        else mat.CopyPropertiesFromMaterial(font.material);
        mat.shader = font.material.shader;
        mat.EnableKeyword("OUTLINE_ON");
        mat.EnableKeyword("UNDERLAY_ON");
        mat.SetFloat("_FaceDilate", 0.2f);
        mat.SetFloat("_OutlineWidth", 0.3f);
        mat.SetColor("_OutlineColor", Ink);
        mat.SetFloat("_OutlineSoftness", 0f);
        mat.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.6f));
        mat.SetFloat("_UnderlayOffsetX", 0.5f);
        mat.SetFloat("_UnderlayOffsetY", -0.9f);
        mat.SetFloat("_UnderlayDilate", 0.35f);
        mat.SetFloat("_UnderlaySoftness", 0.05f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static GameObject NewCanvas(string name, int sortingOrder)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.layer = LayerMask.NameToLayer("UI");
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
        return root;
    }

    static void BuildMenuCanvas(Scene scene, UiAssets ui)
    {
        var root = NewCanvas("MainMenuUI", 0);
        SceneManager.MoveGameObjectToScene(root, scene);
        var menu = root.AddComponent<MainMenuUI>();

        // Gradasi gelap tipis di bawah supaya tombol terbaca di atas arena.
        var shade = NewRect("Shade", root.transform);
        StretchFull(shade);
        var shadeImg = shade.gameObject.AddComponent<Image>();
        shadeImg.color = new Color(0.02f, 0.05f, 0.12f, 0.25f);
        shadeImg.raycastTarget = false;

        // Judul.
        var title = NewRect("Title", root.transform);
        title.anchorMin = title.anchorMax = new Vector2(0.5f, 1f);
        title.pivot = new Vector2(0.5f, 1f);
        title.anchoredPosition = new Vector2(0f, -70f);
        title.sizeDelta = new Vector2(1200f, 340f);
        var titleText = Label(title, ui.Font, ui.TitleMat, "BOMB\nISLAND", 170f, TextAlignmentOptions.Center, Color.white);
        titleText.lineSpacing = -28f;
        titleText.enableVertexGradient = true;
        titleText.colorGradient = new VertexGradient(new Color(1f, 0.95f, 0.45f), new Color(1f, 0.95f, 0.45f),
                                                     new Color(1f, 0.55f, 0.12f), new Color(1f, 0.55f, 0.12f));
        menu.title = title;

        // Panel utama: Start + Settings.
        var main = NewRect("MainPanel", root.transform);
        main.anchorMin = main.anchorMax = new Vector2(0.5f, 0f);
        main.pivot = new Vector2(0.5f, 0f);
        main.anchoredPosition = new Vector2(0f, 150f);
        main.sizeDelta = new Vector2(480f, 260f);
        menu.mainPanel = main.gameObject.AddComponent<CanvasGroup>();
        var mainLayout = main.gameObject.AddComponent<VerticalLayoutGroup>();
        mainLayout.spacing = 26f;
        mainLayout.childAlignment = TextAnchor.LowerCenter;
        mainLayout.childControlWidth = mainLayout.childControlHeight = false;
        mainLayout.childForceExpandWidth = mainLayout.childForceExpandHeight = false;
        menu.startButton = NewButton(main, "START", Yellow, new Vector2(440f, 118f), 68f, ui);
        menu.settingsButton = NewButton(main, "SETTINGS", Blue, new Vector2(380f, 96f), 50f, ui);

        // Panel Settings.
        var (settingsRows, settingsBack) = BuildCardPanel(
            root.transform, "SettingsPanel", "SETTINGS", Blue, 460f, true, out menu.settingsPanel, ui);
        menu.backButton = settingsBack;
        VolumeRow(settingsRows, "MASTER", VolumeSlider.Channel.Master, Yellow, ui);
        VolumeRow(settingsRows, "MUSIC", VolumeSlider.Channel.Music, Blue, ui);
        VolumeRow(settingsRows, "SFX", VolumeSlider.Channel.Sfx, Red, ui);

        // Panel pilihan mode permainan (1 Player vs AI / 2 Players lokal).
        var (modeRows, modeBack) = BuildCardPanel(
            root.transform, "ModePanel", "GAME MODE", Blue, 500f, false, out menu.modePanel, ui);
        menu.modeBackButton = modeBack;
        menu.singlePlayerButton = NewButton(modeRows, "1 PLAYER (VS AI)", Blue, new Vector2(460f, 92f), 38f, ui);
        menu.multiplayerButton = NewButton(modeRows, "2 PLAYERS (LOCAL)", new Color(0.32f, 0.8f, 0.42f), new Vector2(460f, 92f), 38f, ui);
        var hintRt = NewRect("ControlsHint", modeRows);
        hintRt.sizeDelta = new Vector2(680f, 44f);
        var hintTxt = Label(hintRt, ui.Font, null, "P1: WASD + SPACE   |   P2: ARROWS + ENTER", 24f, TextAlignmentOptions.Center, Ink);
        hintTxt.fontStyle = FontStyles.Bold;

        // Panel pilihan durasi pertandingan (2, 3, 5 menit).
        var (timeRows, timeBack) = BuildCardPanel(
            root.transform, "TimePanel", "MATCH TIME", Yellow, 520f, false, out menu.timePanel, ui);
        menu.timeBackButton = timeBack;
        menu.twoMinutesButton = NewButton(timeRows, "2 MINUTES", Yellow, new Vector2(400f, 84f), 44f, ui);
        menu.threeMinutesButton = NewButton(timeRows, "3 MINUTES", Blue, new Vector2(400f, 84f), 44f, ui);
        menu.fiveMinutesButton = NewButton(timeRows, "5 MINUTES", Red, new Vector2(400f, 84f), 44f, ui);

        // Panel pilihan tingkat kesulitan AI (Easy, Medium, Hard).
        var (diffRows, diffBack) = BuildCardPanel(
            root.transform, "DifficultyPanel", "AI DIFFICULTY", Red, 540f, false, out menu.difficultyPanel, ui);
        menu.difficultyBackButton = diffBack;
        menu.easyButton = NewButton(diffRows, "EASY", new Color(0.32f, 0.8f, 0.42f), new Vector2(400f, 84f), 44f, ui);
        menu.mediumButton = NewButton(diffRows, "MEDIUM", Yellow, new Vector2(400f, 84f), 44f, ui);
        menu.hardButton = NewButton(diffRows, "HARD", Red, new Vector2(400f, 84f), 44f, ui);

        // Fade hitam (paling atas).
        var fade = NewRect("Fade", root.transform);
        StretchFull(fade);
        var fadeImg = fade.gameObject.AddComponent<Image>();
        fadeImg.color = Color.black;
        menu.fade = fade.gameObject.AddComponent<CanvasGroup>();
        menu.fade.alpha = 0f;
        menu.fade.blocksRaycasts = false;
    }

    static (RectTransform rows, Button back) BuildCardPanel(
        Transform parent, string name, string title, Color ribbonColor, float ribbonWidth,
        bool stretchRows, out CanvasGroup group, UiAssets ui)
    {
        var panel = NewRect(name, parent);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = new Vector2(0f, -70f);
        panel.sizeDelta = new Vector2(820f, 560f);
        group = panel.gameObject.AddComponent<CanvasGroup>();
        var card = panel.gameObject.AddComponent<Image>();
        card.sprite = ui.Badge;
        card.type = Image.Type.Sliced;
        card.pixelsPerUnitMultiplier = 0.6f;
        card.color = Cream;
        AddShadow(panel, 8f);

        var header = Ribbon(panel, title, ribbonColor, new Vector2(ribbonWidth, 104f), ui);
        header.anchoredPosition = new Vector2(0f, 46f);

        var rows = NewRect("Rows", panel);
        rows.anchorMin = Vector2.zero;
        rows.anchorMax = Vector2.one;
        rows.offsetMin = new Vector2(60f, 150f);
        rows.offsetMax = new Vector2(-60f, -90f);
        var rowLayout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        rowLayout.spacing = stretchRows ? 22f : 18f;
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.childControlWidth = stretchRows;
        rowLayout.childControlHeight = false;
        rowLayout.childForceExpandWidth = stretchRows;
        rowLayout.childForceExpandHeight = false;

        var back = NewButton(panel, "BACK", Yellow, new Vector2(280f, 90f), 48f, ui);
        var backRt = (RectTransform)back.transform;
        backRt.anchorMin = backRt.anchorMax = new Vector2(0.5f, 0f);
        backRt.pivot = new Vector2(0.5f, 0.5f);
        backRt.anchoredPosition = new Vector2(0f, 74f);
        return (rows, back);
    }

    static void VolumeRow(RectTransform parent, string label, VolumeSlider.Channel channel, Color fill, UiAssets ui)
    {
        var row = NewRect(label + "Row", parent);
        row.sizeDelta = new Vector2(0f, 76f);

        var name = NewRect("Label", row);
        name.anchorMin = new Vector2(0f, 0f);
        name.anchorMax = new Vector2(0f, 1f);
        name.pivot = new Vector2(0f, 0.5f);
        name.sizeDelta = new Vector2(200f, 0f);
        Label(name, ui.Font, ui.TextMat, label, 44f, TextAlignmentOptions.MidlineLeft, Color.white);

        var value = NewRect("Value", row);
        value.anchorMin = new Vector2(1f, 0f);
        value.anchorMax = new Vector2(1f, 1f);
        value.pivot = new Vector2(1f, 0.5f);
        value.sizeDelta = new Vector2(130f, 0f);
        var valueText = Label(value, ui.Font, ui.TextMat, "80%", 40f, TextAlignmentOptions.MidlineRight, Color.white);

        // Slider: track gelap bergaris tepi, isi berwarna, kenop bulat.
        var sliderRt = NewRect("Slider", row);
        sliderRt.anchorMin = new Vector2(0f, 0.5f);
        sliderRt.anchorMax = new Vector2(1f, 0.5f);
        sliderRt.offsetMin = new Vector2(220f, -20f);
        sliderRt.offsetMax = new Vector2(-150f, 20f);
        var slider = sliderRt.gameObject.AddComponent<Slider>();

        var bg = NewRect("Background", sliderRt);
        StretchFull(bg);
        var bgImg = bg.gameObject.AddComponent<Image>();
        bgImg.sprite = ui.Badge;
        bgImg.type = Image.Type.Sliced;
        bgImg.pixelsPerUnitMultiplier = 2.6f;
        bgImg.color = new Color(0.3f, 0.3f, 0.38f);

        var fillArea = NewRect("Fill Area", sliderRt);
        StretchFull(fillArea);
        fillArea.offsetMin = new Vector2(6f, 6f);
        fillArea.offsetMax = new Vector2(-6f, -6f);
        var fillRt = NewRect("Fill", fillArea);
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.sizeDelta = Vector2.zero;
        var fillImg = fillRt.gameObject.AddComponent<Image>();
        fillImg.sprite = ui.Panel;
        fillImg.type = Image.Type.Sliced;
        fillImg.pixelsPerUnitMultiplier = 3.2f;
        fillImg.color = fill;
        fillImg.raycastTarget = false;

        var handleArea = NewRect("Handle Slide Area", sliderRt);
        StretchFull(handleArea);
        handleArea.offsetMin = new Vector2(20f, 0f);
        handleArea.offsetMax = new Vector2(-20f, 0f);
        var handle = NewRect("Handle", handleArea);
        handle.anchorMin = new Vector2(0f, 0.5f);
        handle.anchorMax = new Vector2(0f, 0.5f);
        handle.sizeDelta = new Vector2(64f, 64f);
        var handleImg = handle.gameObject.AddComponent<Image>();
        handleImg.sprite = ui.Knob;

        slider.fillRect = fillRt;
        slider.handleRect = handle;
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        var colors = slider.colors;
        colors.highlightedColor = new Color(1f, 0.95f, 0.75f);
        colors.selectedColor = new Color(1f, 0.92f, 0.6f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
        slider.colors = colors;

        var vs = sliderRt.gameObject.AddComponent<VolumeSlider>();
        vs.channel = channel;
        vs.valueText = valueText;
    }

    // ------------------------------------------------------------------ Game Over

    [MenuItem("Tools/Bomberman/Build Game Over UI")]
    public static void BuildGameOver()
    {
        if (Application.isPlaying) { Debug.LogWarning("HudBuilder: keluar dari Play mode dulu."); return; }
        BuildAudioLibrary();
        var ui = LoadUiAssets();
        if (ui.Font == null) return;

        var old = GameObject.Find("GameOverUI");
        if (old != null) Object.DestroyImmediate(old);

        var root = NewCanvas("GameOverUI", 10);
        var go = root.AddComponent<GameOverUI>();
        go.playerPortrait = ui.PlayerPortrait;
        go.enemyPortrait = ui.EnemyPortrait;

        var panel = NewRect("Panel", root.transform);
        StretchFull(panel);
        go.panel = panel.gameObject;

        var dim = NewRect("Dim", panel);
        StretchFull(dim);
        var dimImg = dim.gameObject.AddComponent<Image>();
        dimImg.color = new Color(0.02f, 0.04f, 0.1f, 0.62f);
        go.overlay = dim.gameObject.AddComponent<CanvasGroup>();

        var card = NewRect("Card", panel);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = new Vector2(0f, -20f);
        card.sizeDelta = new Vector2(760f, 640f);
        var cardImg = card.gameObject.AddComponent<Image>();
        cardImg.sprite = ui.Badge;
        cardImg.type = Image.Type.Sliced;
        cardImg.pixelsPerUnitMultiplier = 0.6f;
        cardImg.color = Cream;
        AddShadow(card, 10f);
        go.card = card;

        var ribbon = Ribbon(card, "GAME OVER", Red, new Vector2(620f, 130f), ui);
        ribbon.anchoredPosition = new Vector2(0f, 52f);
        go.ribbon = ribbon.GetComponent<Image>();
        go.title = ribbon.GetComponentInChildren<TMP_Text>();

        // Potret pemenang dengan lingkaran cahaya di belakangnya.
        var glow = NewRect("Glow", card);
        glow.anchorMin = glow.anchorMax = new Vector2(0.5f, 1f);
        glow.anchoredPosition = new Vector2(0f, -205f);
        glow.sizeDelta = new Vector2(250f, 250f);
        var glowImg = glow.gameObject.AddComponent<Image>();
        glowImg.sprite = ui.Disk;
        glowImg.color = new Color(1f, 0.85f, 0.4f, 0.45f);
        glowImg.raycastTarget = false;

        var portrait = NewRect("Portrait", card);
        portrait.anchorMin = portrait.anchorMax = new Vector2(0.5f, 1f);
        portrait.anchoredPosition = new Vector2(0f, -205f);
        portrait.sizeDelta = new Vector2(210f, 210f);
        var portraitImg = portrait.gameObject.AddComponent<Image>();
        portraitImg.sprite = ui.PlayerPortrait;
        portraitImg.preserveAspect = true;
        portraitImg.raycastTarget = false;
        go.portrait = portraitImg;

        var sub = NewRect("Subtitle", card);
        sub.anchorMin = sub.anchorMax = new Vector2(0.5f, 1f);
        sub.anchoredPosition = new Vector2(0f, -390f);
        sub.sizeDelta = new Vector2(640f, 110f);
        go.subtitle = Label(sub, ui.Font, null, "Island champion!\nTIME  00:00", 40f, TextAlignmentOptions.Center, Ink);
        go.subtitle.fontStyle = FontStyles.Bold;
        go.subtitle.lineSpacing = 8f;

        var buttons = NewRect("Buttons", card);
        buttons.anchorMin = buttons.anchorMax = new Vector2(0.5f, 0f);
        buttons.pivot = new Vector2(0.5f, 0f);
        buttons.anchoredPosition = new Vector2(0f, 44f);
        buttons.sizeDelta = new Vector2(660f, 96f);
        var row = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 30f;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = false;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        go.restartButton = NewButton(buttons, "PLAY AGAIN", Yellow, new Vector2(320f, 92f), 44f, ui);
        go.menuButton = NewButton(buttons, "MAIN MENU", Blue, new Vector2(300f, 92f), 44f, ui);

        panel.gameObject.SetActive(false);

        // Efek suara gameplay.
        if (Object.FindAnyObjectByType<GameSfx>() == null)
            new GameObject("GameSfx", typeof(GameSfx));

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("HudBuilder: Game Over UI dibuat.");
    }

    // ------------------------------------------------------------------ Pause

    const string PauseIconPath = Dir + "/Icon_Pause.png";

    [MenuItem("Tools/Bomberman/Build Pause UI")]
    public static void BuildPause()
    {
        if (Application.isPlaying) { Debug.LogWarning("HudBuilder: keluar dari Play mode dulu."); return; }
        var ui = LoadUiAssets();
        if (ui.Font == null) return;
        var icon = SaveSprite(PauseIconPath, DrawPauseIcon(), Vector4.zero);

        var old = GameObject.Find("PauseUI");
        if (old != null) Object.DestroyImmediate(old);

        // Di atas HUD (9) & Game Over (10); tombol pause disembunyikan saat ronde selesai jadi tidak bertumpuk.
        var root = NewCanvas("PauseUI", 11);
        var pause = root.AddComponent<PauseMenuUI>();

        // Tombol pause: badge kuning seukuran badge waktu, pojok kiri atas.
        var btnRt = NewRect("PauseButton", root.transform);
        btnRt.anchorMin = btnRt.anchorMax = btnRt.pivot = new Vector2(0f, 1f);
        btnRt.anchoredPosition = new Vector2(24f, -20f);
        btnRt.sizeDelta = new Vector2(88f, 88f);
        var btnImg = btnRt.gameObject.AddComponent<Image>();
        btnImg.sprite = ui.Badge;
        btnImg.type = Image.Type.Sliced;
        btnImg.pixelsPerUnitMultiplier = 1.4f;
        btnImg.color = Yellow;
        AddShadow(btnRt, 5f);
        var btn = btnRt.gameObject.AddComponent<Button>();
        var colors = btn.colors;
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f);
        colors.fadeDuration = 0.05f;
        btn.colors = colors;
        btnRt.gameObject.AddComponent<UIButtonJuice>();
        var iconRt = NewRect("Icon", btnRt);
        StretchFull(iconRt);
        iconRt.offsetMin = new Vector2(18f, 18f);
        iconRt.offsetMax = new Vector2(-18f, -16f);
        var iconImg = iconRt.gameObject.AddComponent<Image>();
        iconImg.sprite = icon;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        pause.pauseButton = btn;

        // Menu jeda.
        var panel = NewRect("Panel", root.transform);
        StretchFull(panel);
        pause.panel = panel.gameObject;
        var dim = NewRect("Dim", panel);
        StretchFull(dim);
        dim.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.04f, 0.1f, 0.6f);
        pause.overlay = dim.gameObject.AddComponent<CanvasGroup>();

        var card = NewRect("Card", panel);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = new Vector2(0f, -30f);
        card.sizeDelta = new Vector2(820f, 600f);
        var cardImg = card.gameObject.AddComponent<Image>();
        cardImg.sprite = ui.Badge;
        cardImg.type = Image.Type.Sliced;
        cardImg.pixelsPerUnitMultiplier = 0.6f;
        cardImg.color = Cream;
        AddShadow(card, 10f);
        pause.card = card;

        var ribbon = Ribbon(card, "PAUSED", Blue, new Vector2(440f, 110f), ui);
        ribbon.anchoredPosition = new Vector2(0f, 48f);

        var rows = NewRect("Rows", card);
        rows.anchorMin = Vector2.zero;
        rows.anchorMax = Vector2.one;
        rows.offsetMin = new Vector2(60f, 170f);
        rows.offsetMax = new Vector2(-60f, -90f);
        var rowLayout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        rowLayout.spacing = 18f;
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = false;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = false;
        VolumeRow(rows, "MASTER", VolumeSlider.Channel.Master, Yellow, ui);
        VolumeRow(rows, "MUSIC", VolumeSlider.Channel.Music, Blue, ui);
        VolumeRow(rows, "SFX", VolumeSlider.Channel.Sfx, Red, ui);

        var buttons = NewRect("Buttons", card);
        buttons.anchorMin = buttons.anchorMax = new Vector2(0.5f, 0f);
        buttons.pivot = new Vector2(0.5f, 0f);
        buttons.anchoredPosition = new Vector2(0f, 44f);
        buttons.sizeDelta = new Vector2(740f, 96f);
        var row = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 24f;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = false;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        pause.resumeButton = NewButton(buttons, "RESUME", Yellow, new Vector2(230f, 90f), 42f, ui);
        pause.restartButton = NewButton(buttons, "RESTART", Blue, new Vector2(230f, 90f), 42f, ui);
        pause.menuButton = NewButton(buttons, "MAIN MENU", Red, new Vector2(240f, 90f), 40f, ui);

        panel.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("HudBuilder: Pause UI dibuat.");
    }

    static Raster DrawPauseIcon()
    {
        var r = new Raster(128);
        var a0 = new Vector2(44, 30); var a1 = new Vector2(44, 98);
        var b0 = new Vector2(84, 30); var b1 = new Vector2(84, 98);
        r.Fill(p => Mathf.Min(Capsule(p, a0, a1, 15f), Capsule(p, b0, b1, 15f)) - 7f, Ink);
        var shade = new Color(0.78f, 0.8f, 0.88f);
        r.Fill(p => Capsule(p, a0, a1, 15f), shade);
        r.Fill(p => Capsule(p, b0, b1, 15f), shade);
        r.Fill(p => Capsule(p, a0 + new Vector2(-2, 3), a1 + new Vector2(-2, 0), 12f), Color.white);
        r.Fill(p => Capsule(p, b0 + new Vector2(-2, 3), b1 + new Vector2(-2, 0), 12f), Color.white);
        return r;
    }

    // ------------------------------------------------------------------ Komponen

    static Button NewButton(RectTransform parent, string label, Color color, Vector2 size, float fontSize, UiAssets ui)
    {
        var rt = NewRect(label.Replace(" ", "") + "Button", parent);
        rt.sizeDelta = size;
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = ui.Badge;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.8f;
        img.color = color;
        AddShadow(rt, 7f);
        var b = rt.gameObject.AddComponent<Button>();
        var colors = b.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f);
        colors.selectedColor = new Color(1f, 1f, 1f);
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f);
        colors.fadeDuration = 0.05f;
        b.colors = colors;
        rt.gameObject.AddComponent<UIButtonJuice>();

        var text = NewRect("Label", rt);
        StretchFull(text);
        text.offsetMin = new Vector2(16f, 6f);
        text.offsetMax = new Vector2(-16f, -2f);
        Label(text, ui.Font, ui.TextMat, label, fontSize, TextAlignmentOptions.Center, Color.white);
        return b;
    }

    static RectTransform Ribbon(RectTransform parent, string text, Color color, Vector2 size, UiAssets ui)
    {
        var rt = NewRect("Ribbon", parent);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = size;
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = ui.Badge;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.7f;
        img.color = color;
        img.raycastTarget = false;
        AddShadow(rt, 6f);
        var label = NewRect("Title", rt);
        StretchFull(label);
        label.offsetMin = new Vector2(20f, 8f);
        label.offsetMax = new Vector2(-20f, -4f);
        Label(label, ui.Font, ui.TitleMat, text, size.y * 0.62f, TextAlignmentOptions.Center, Color.white);
        return rt;
    }

    static TMP_Text Label(RectTransform rt, TMP_FontAsset font, Material mat, string value, float size,
                          TextAlignmentOptions align, Color color)
    {
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font;
        if (mat != null) t.fontSharedMaterial = mat;
        t.text = value;
        t.fontSize = size;
        t.enableAutoSizing = true;
        t.fontSizeMin = size * 0.5f;
        t.fontSizeMax = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = color;
        t.raycastTarget = false;
        return t;
    }

    static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void AddShadow(RectTransform rt, float distance)
    {
        var s = rt.gameObject.AddComponent<Shadow>();
        s.effectColor = new Color(0f, 0f, 0f, 0.4f);
        s.effectDistance = new Vector2(0f, -distance);
    }

    static Raster DrawKnob()
    {
        var r = new Raster(128);
        var c = new Vector2(64, 64);
        r.Fill(p => Circle(p, c, 62f), Ink);
        r.Fill(p => Circle(p, c + new Vector2(0, -3), 50f), new Color(0.85f, 0.86f, 0.9f));
        r.Fill(p => Circle(p, c + new Vector2(0, 2), 47f), Color.white);
        r.Fill(p => Ellipse(p, new Vector2(50, 84), new Vector2(15, 9)), new Color(1f, 1f, 1f, 0.9f));
        return r;
    }
}
