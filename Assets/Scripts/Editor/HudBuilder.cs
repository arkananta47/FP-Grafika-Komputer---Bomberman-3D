using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Membuat aset & objek HUD: ikon PNG (bom, api, sepatu), sprite panel bersudut bulat, panel bergaris tepi,
/// dan lingkaran (untuk pie) yang digambar lewat script (SDF + anti-alias), material TMP dengan outline, lalu
/// Canvas "HUD" di scene aktif:
/// - Pemain: potret di pojok kiri bawah, kartu power-up kecil bertumpuk vertikal di atasnya.
/// - Musuh (objek dengan EnemyAIController): potret di pojok kanan atas, kartu power-up bertumpuk di bawahnya.
/// - Badge waktu permainan di tengah atas.
/// Potret dirender dari prefab karakter (Player.prefab / Enemy.prefab) dengan kamera sementara.
/// Menu: Tools → Bomberman → Build HUD. Menjalankan ulang MENIMPA ikon & mengganti objek HUD di scene.
/// </summary>
public static partial class HudBuilder
{
    const string Dir = "Assets/UI/HUD";
    const string PanelPath = Dir + "/UI_Panel.png";
    const string BombIconPath = Dir + "/Icon_Bomb.png";
    const string FlameIconPath = Dir + "/Icon_Flame.png";
    const string ShoeIconPath = Dir + "/Icon_Shoe.png";
    const string DiskPath = Dir + "/UI_Disk.png";
    const string BadgePath = Dir + "/UI_PanelOutlined.png";
    const string PlayerPortraitPath = Dir + "/Portrait_Player.png";
    const string EnemyPortraitPath = Dir + "/Portrait_Enemy.png";
    const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player.prefab";
    const string EnemyPrefabPath = "Assets/Prefabs/Characters/Enemy.prefab";

    static readonly Color PlayerColor = new Color(0.3f, 0.75f, 1f);
    static readonly Color EnemyColor = new Color(1f, 0.35f, 0.3f);
    const string TextMatPath = Dir + "/HUD_Text_Outline.mat";
    const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    /// <summary>Tinggi area HUD (unit referensi 1080p) — dipakai untuk CameraFit.topInset.</summary>
    public const float ReservedHeight = 112f; // badge waktu: 20 jarak atas + 88 tinggi + 4

    static readonly Color Ink = new Color(0.07f, 0.06f, 0.1f, 1f);

    [MenuItem("Tools/Bomberman/Build HUD")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("HudBuilder: keluar dari Play mode dulu.");
            return;
        }
        Directory.CreateDirectory(Dir);

        var panel = SaveSprite(PanelPath, DrawPanel(), new Vector4(26, 26, 26, 26));
        var bomb = SaveSprite(BombIconPath, DrawBomb(), Vector4.zero);
        var flame = SaveSprite(FlameIconPath, DrawFlame(), Vector4.zero);
        var shoe = SaveSprite(ShoeIconPath, DrawShoe(), Vector4.zero);
        var disk = SaveSprite(DiskPath, DrawDisk(), Vector4.zero);
        var badge = SaveSprite(BadgePath, DrawOutlinedPanel(), new Vector4(30, 30, 30, 30));
        var playerPortrait = SavePortrait(PlayerPortraitPath, PlayerPrefabPath, PlayerColor);
        var enemyPortrait = SavePortrait(EnemyPortraitPath, EnemyPrefabPath, EnemyColor);
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (font == null)
        {
            Debug.LogError("HudBuilder: font TMP tidak ditemukan. Import TMP Essential Resources dulu.");
            return;
        }
        var textMat = MakeTextMaterial(font);
        BuildScene(new Sprites { Panel = panel, Bomb = bomb, Flame = flame, Shoe = shoe, Disk = disk, Badge = badge,
                                 PlayerPortrait = playerPortrait, EnemyPortrait = enemyPortrait },
                   font, textMat);
    }

    // ---------- Scene ----------

    struct Sprites
    {
        public Sprite Panel, Bomb, Flame, Shoe, Disk, Badge, PlayerPortrait, EnemyPortrait;
    }

    const float CardWidth = 124f;
    const float CardHeight = 64f;
    const float CardIcon = 50f;
    const float PortraitSize = 124f;

    static void BuildScene(Sprites sp, TMP_FontAsset font, Material textMat)
    {
        var old = GameObject.Find("HUD");
        if (old != null) UnityEngine.Object.DestroyImmediate(old);

        var root = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.layer = LayerMask.NameToLayer("UI");
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Di bawah panel Game Over (kalau ada).
        int sorting = 0;
        var gameOver = UnityEngine.Object.FindAnyObjectByType<GameOverUI>();
        if (gameOver != null)
        {
            var goCanvas = gameOver.GetComponentInParent<Canvas>();
            if (goCanvas == null) goCanvas = gameOver.GetComponentInChildren<Canvas>(true);
            if (goCanvas != null) sorting = goCanvas.sortingOrder - 1;
        }
        canvas.sortingOrder = sorting;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f; // tinggi HUD selalu sama terhadap tinggi layar → topInset kamera tetap pas

        var player = UnityEngine.Object.FindAnyObjectByType<PlayerInputController>();
        BuildCharacterPanel(root.transform, "PlayerPanel", player != null ? player.gameObject : null, sp.PlayerPortrait,
                            "YOU", PlayerColor, topRight: false, sp, font, textMat);
        var enemy = UnityEngine.Object.FindAnyObjectByType<EnemyAIController>();
        if (enemy != null)
            BuildCharacterPanel(root.transform, "EnemyPanel", enemy.gameObject, sp.EnemyPortrait,
                                "CPU", EnemyColor, topRight: true, sp, font, textMat);
        BuildTimer(root.transform, sp, font, textMat);

        // Kamera (mode fit seluruh arena): sisakan ruang untuk badge waktu di atas.
        var fit = UnityEngine.Object.FindAnyObjectByType<CameraFit>();
        if (fit != null)
        {
            Undo.RecordObject(fit, "HUD top inset");
            fit.topInset = ReservedHeight / 1080f;
            EditorUtility.SetDirty(fit);
            fit.Fit();
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("HudBuilder: HUD dibuat, CameraFit.topInset = " + (ReservedHeight / 1080f).ToString("F3"));
    }

    /// <summary>
    /// Panel satu karakter: potret di pojok layar + kolom kartu power-up. Pemain (kiri bawah): kartu di atas
    /// potret. Musuh (kanan atas): kartu di bawah potret.
    /// </summary>
    static void BuildCharacterPanel(Transform root, string name, GameObject target, Sprite portrait, string tag, Color tagColor,
                                    bool topRight, Sprites sp, TMP_FontAsset font, Material textMat)
    {
        var panel = NewRect(name, root);
        var corner = topRight ? new Vector2(1f, 1f) : Vector2.zero;
        panel.anchorMin = panel.anchorMax = panel.pivot = corner;
        panel.anchoredPosition = topRight ? new Vector2(-24f, -24f) : new Vector2(24f, 24f);
        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        // Label nama menonjol ~16px di bawah potret: musuh (kolom di bawah potret) butuh jarak lebih besar.
        layout.spacing = topRight ? 30f : 12f;
        layout.childAlignment = topRight ? TextAnchor.UpperRight : TextAnchor.LowerLeft;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var hud = panel.gameObject.AddComponent<PowerUpHUD>();
        hud.target = target;

        if (topRight) BuildPortrait(panel, portrait, tag, tagColor, sp, font, textMat);

        var row = NewRect("PowerUps", panel);
        var rowLayout = row.gameObject.AddComponent<VerticalLayoutGroup>();
        rowLayout.spacing = 8f;
        rowLayout.childAlignment = topRight ? TextAnchor.UpperRight : TextAnchor.LowerLeft;
        rowLayout.childControlWidth = rowLayout.childControlHeight = false;
        rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;
        var rowFit = row.gameObject.AddComponent<ContentSizeFitter>();
        rowFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        rowFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        float textLeft = 8f + CardIcon + 6f;

        var bombCard = NewCard("BombCard", row, sp.Panel, CardWidth);
        NewIcon(bombCard, sp.Bomb);
        hud.bombCard = bombCard;
        hud.bombText = NewText(bombCard, font, textMat, "1/1", new Vector2(textLeft, 0), new Vector2(-8, 0));

        var rangeCard = NewCard("RangeCard", row, sp.Panel, CardWidth);
        NewIcon(rangeCard, sp.Flame);
        hud.rangeCard = rangeCard;
        hud.rangeText = NewText(rangeCard, font, textMat, "2", new Vector2(textLeft, 0), new Vector2(-8, 0));

        var speedCard = NewCard("SpeedCard", row, sp.Panel, CardWidth);
        NewIcon(speedCard, sp.Shoe);
        hud.speedCard = speedCard;
        hud.speedGroup = speedCard.gameObject.AddComponent<CanvasGroup>();
        hud.speedGroup.alpha = hud.inactiveAlpha;

        // Pie sisa waktu: cincin gelap (outline) → piringan latar → pie berwarna yang menyusut → angka detik.
        const float pieSize = 50f;
        var pie = NewRect("SpeedPie", speedCard);
        pie.anchorMin = pie.anchorMax = new Vector2(0f, 0.5f);
        pie.pivot = new Vector2(0.5f, 0.5f);
        pie.anchoredPosition = new Vector2(textLeft + pieSize * 0.5f, 0f);
        pie.sizeDelta = new Vector2(pieSize, pieSize);
        var ring = pie.gameObject.AddComponent<Image>();
        ring.sprite = sp.Disk;
        ring.color = Ink;
        ring.raycastTarget = false;

        var back = NewRect("Back", pie);
        Stretch(back, 4f);
        var backImg = back.gameObject.AddComponent<Image>();
        backImg.sprite = sp.Disk;
        backImg.color = new Color(1f, 1f, 1f, 0.16f);
        backImg.raycastTarget = false;

        var fill = NewRect("Fill", pie);
        Stretch(fill, 4f);
        var fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.sprite = sp.Disk;
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Radial360;
        fillImg.fillOrigin = (int)Image.Origin360.Top;
        fillImg.fillClockwise = false; // menyusut searah jarum jam, seperti jam yang berjalan
        fillImg.fillAmount = 1f;
        fillImg.color = hud.speedPieColor;
        fillImg.raycastTarget = false;
        fillImg.enabled = false;
        hud.speedPie = fillImg;

        hud.speedText = NewText(pie, font, textMat, "-", Vector2.zero, Vector2.zero);
        hud.speedText.alignment = TextAlignmentOptions.Center;
        hud.speedText.fontSizeMax = 30f;
        hud.speedText.fontSizeMin = 16f;

        if (!topRight) BuildPortrait(panel, portrait, tag, tagColor, sp, font, textMat);
    }

    /// <summary>Potret bulat karakter + label nama (pil berwarna) di bagian bawahnya.</summary>
    static void BuildPortrait(RectTransform parent, Sprite portrait, string tag, Color tagColor, Sprites sp,
                              TMP_FontAsset font, Material textMat)
    {
        var frame = NewRect("Portrait", parent);
        frame.sizeDelta = new Vector2(PortraitSize, PortraitSize);
        var img = frame.gameObject.AddComponent<Image>();
        img.sprite = portrait;
        img.preserveAspect = true;
        img.raycastTarget = false;
        var shadow = frame.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -5f);

        var label = NewRect("Tag", frame);
        label.anchorMin = label.anchorMax = new Vector2(0.5f, 0f);
        label.pivot = new Vector2(0.5f, 0.5f);
        label.anchoredPosition = new Vector2(0f, 4f);
        label.sizeDelta = new Vector2(84f, 40f);
        var tagImg = label.gameObject.AddComponent<Image>();
        tagImg.sprite = sp.Badge;
        tagImg.type = Image.Type.Sliced;
        tagImg.pixelsPerUnitMultiplier = 1.6f;
        tagImg.color = tagColor;
        tagImg.raycastTarget = false;
        var text = NewText(label, font, textMat, tag, new Vector2(6f, 2f), new Vector2(-6f, -2f));
        text.alignment = TextAlignmentOptions.Center;
        text.fontSizeMax = 26f;
        text.fontSizeMin = 14f;
    }

    /// <summary>Badge waktu permainan di tengah atas: pil kuning bergaris tepi berisi mm:ss.</summary>
    static void BuildTimer(Transform root, Sprites sp, TMP_FontAsset font, Material textMat)
    {
        var badge = NewRect("GameTimer", root);
        badge.anchorMin = badge.anchorMax = new Vector2(0.5f, 1f);
        badge.pivot = new Vector2(0.5f, 1f);
        badge.anchoredPosition = new Vector2(0f, -20f);
        badge.sizeDelta = new Vector2(200f, 88f);
        var img = badge.gameObject.AddComponent<Image>();
        img.sprite = sp.Badge;
        img.type = Image.Type.Sliced;
        img.color = new Color(1f, 0.8f, 0.2f);
        img.raycastTarget = false;
        var shadow = badge.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.4f);
        shadow.effectDistance = new Vector2(0f, -6f);

        var text = NewText(badge, font, textMat, "00:00", new Vector2(18f, 4f), new Vector2(-18f, -4f));
        text.alignment = TextAlignmentOptions.Center;
        text.fontSizeMax = 64f;

        var timer = root.gameObject.AddComponent<GameTimerHUD>();
        timer.timeText = text;
        timer.badge = badge;
        timer.countDown = true;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static RectTransform NewCard(string name, RectTransform parent, Sprite panel, float width)
    {
        var rt = NewRect(name, parent);
        rt.sizeDelta = new Vector2(width, CardHeight);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = panel;
        img.type = Image.Type.Sliced;
        img.color = new Color(0.05f, 0.06f, 0.11f, 0.66f);
        img.raycastTarget = false;
        var shadow = rt.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -5f);
        return rt;
    }

    static void NewIcon(RectTransform card, Sprite sprite)
    {
        var rt = NewRect("Icon", card);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(8f, 0f);
        rt.sizeDelta = new Vector2(CardIcon, CardIcon);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
    }

    static TMP_Text NewText(RectTransform card, TMP_FontAsset font, Material mat, string value, Vector2 offsetMin, Vector2 offsetMax)
    {
        var rt = NewRect("Value", card);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.fontSharedMaterial = mat;
        t.text = value;
        t.fontSize = 40f;
        t.enableAutoSizing = true;
        t.fontSizeMin = 20f;
        t.fontSizeMax = 40f;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    static Material MakeTextMaterial(TMP_FontAsset font)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(TextMatPath);
        if (mat == null)
        {
            mat = new Material(font.material);
            AssetDatabase.CreateAsset(mat, TextMatPath);
        }
        else mat.CopyPropertiesFromMaterial(font.material);
        mat.shader = font.material.shader;
        mat.EnableKeyword("OUTLINE_ON");
        mat.EnableKeyword("UNDERLAY_ON");
        mat.SetFloat("_FaceDilate", 0.15f);
        mat.SetFloat("_OutlineWidth", 0.24f);
        mat.SetColor("_OutlineColor", Ink);
        mat.SetFloat("_OutlineSoftness", 0f);
        mat.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.55f));
        mat.SetFloat("_UnderlayOffsetX", 0.35f);
        mat.SetFloat("_UnderlayOffsetY", -0.6f);
        mat.SetFloat("_UnderlayDilate", 0.25f);
        mat.SetFloat("_UnderlaySoftness", 0.1f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    // ---------- PNG ----------

    static Sprite SaveSprite(string path, Raster r, Vector4 border)
    {
        var tex = new Texture2D(r.Size, r.Size, TextureFormat.RGBA32, false);
        tex.SetPixels(r.Px);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.spriteBorder = border;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>
    /// Render kepala karakter dari prefab dengan kamera sementara (latar warna polos), lalu dipotong bulat
    /// dengan cincin gelap. Null jika prefab tidak ada.
    /// </summary>
    static Sprite SavePortrait(string path, string prefabPath, Color background)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("HudBuilder: prefab tidak ditemukan untuk potret: " + prefabPath);
            return null;
        }

        const int renderSize = 512;
        var origin = new Vector3(0f, -500f, 0f);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.hideFlags = HideFlags.HideAndDontSave;
        inst.transform.SetPositionAndRotation(origin, Quaternion.Euler(0f, 160f, 0f));

        var camGo = new GameObject("PortraitCamera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;
        cam.fieldOfView = 24f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 20f;
        var focus = origin + new Vector3(0f, 0.82f, 0f);
        cam.transform.position = focus + new Vector3(0f, 0.12f, -2.1f);
        cam.transform.LookAt(focus);

        var rt = RenderTexture.GetTemporary(renderSize, renderSize, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();

        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var shot = new Texture2D(renderSize, renderSize, TextureFormat.RGBA32, false);
        shot.ReadPixels(new Rect(0, 0, renderSize, renderSize), 0, 0);
        shot.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        UnityEngine.Object.DestroyImmediate(camGo);
        UnityEngine.Object.DestroyImmediate(inst);

        // Potong bulat: cincin gelap luar, isi = hasil render.
        var r = new Raster(256);
        var c = new Vector2(128, 128);
        r.Fill(p => Circle(p, c, 126f), Ink);
        const float inner = 116f;
        for (int y = 0; y < r.Size; y++)
        for (int x = 0; x < r.Size; x++)
        {
            var p = new Vector2(x + 0.5f, y + 0.5f);
            float a = Mathf.Clamp01(0.5f - Circle(p, c, inner));
            if (a <= 0f) continue;
            var col = shot.GetPixelBilinear(p.x / r.Size, p.y / r.Size);
            col.a = 1f;
            int i = y * r.Size + x;
            r.Px[i] = Color.Lerp(r.Px[i], col, a);
        }
        UnityEngine.Object.DestroyImmediate(shot);
        return SaveSprite(path, r, Vector4.zero);
    }

    class Raster
    {
        public readonly int Size;
        public readonly Color[] Px;

        public Raster(int size)
        {
            Size = size;
            Px = new Color[size * size];
        }

        /// <summary>Isi bentuk SDF (negatif = di dalam, satuan piksel) dengan warna, anti-alias 1 piksel.</summary>
        public void Fill(Func<Vector2, float> sdf, Color c)
        {
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float a = Mathf.Clamp01(0.5f - sdf(new Vector2(x + 0.5f, y + 0.5f))) * c.a;
                if (a <= 0f) continue;
                int i = y * Size + x;
                var dst = Px[i];
                float outA = a + dst.a * (1f - a);
                var o = (c * a + dst * dst.a * (1f - a)) / outA;
                o.a = outA;
                Px[i] = o;
            }
        }
    }

    static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

    static float Box(Vector2 p, Vector2 c, Vector2 half, float r)
    {
        var d = p - c;
        var q = new Vector2(Mathf.Abs(d.x), Mathf.Abs(d.y)) - half + new Vector2(r, r);
        return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        var pa = p - a;
        var ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - r;
    }

    static float Ellipse(Vector2 p, Vector2 c, Vector2 radius)
    {
        var d = p - c;
        return (new Vector2(d.x / radius.x, d.y / radius.y).magnitude - 1f) * Mathf.Min(radius.x, radius.y);
    }

    static float SmoothMin(float a, float b, float k)
    {
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
        return Mathf.Lerp(b, a, h) - k * h * (1f - h);
    }

    static Raster DrawPanel()
    {
        var r = new Raster(64);
        r.Fill(p => Box(p, new Vector2(32, 32), new Vector2(31.5f, 31.5f), 24f), Color.white);
        return r;
    }

    /// <summary>Panel bersudut bulat: garis tepi gelap tebal + isi putih (diwarnai lewat Image.color).</summary>
    static Raster DrawOutlinedPanel()
    {
        var r = new Raster(64);
        r.Fill(p => Box(p, new Vector2(32, 32), new Vector2(31.5f, 31.5f), 26f), Ink);
        r.Fill(p => Box(p, new Vector2(32, 32), new Vector2(26f, 26f), 20.5f), Color.white);
        // Kilap tipis di atas untuk kesan kartun.
        r.Fill(p => Box(p, new Vector2(32, 50), new Vector2(18f, 2.5f), 2.5f), new Color(1f, 1f, 1f, 0.55f));
        return r;
    }

    static Raster DrawDisk()
    {
        var r = new Raster(128);
        r.Fill(p => Circle(p, new Vector2(64, 64), 63.5f), Color.white);
        return r;
    }

    static Raster DrawBomb()
    {
        var r = new Raster(128);
        var bodyC = new Vector2(58, 54);
        Func<Vector2, float> body = p => Circle(p, bodyC, 40f);
        Func<Vector2, float> cap = p => Box(p, new Vector2(86, 87), new Vector2(11, 10), 3f);
        Func<Vector2, float> fuse = p => Capsule(p, new Vector2(91, 96), new Vector2(101, 108), 3.5f);
        r.Fill(p => Mathf.Min(body(p), Mathf.Min(cap(p), fuse(p))) - 6f, Ink);
        r.Fill(body, new Color(0.2f, 0.2f, 0.27f));
        r.Fill(p => Circle(p, bodyC + new Vector2(4, -4), 34f), new Color(0.13f, 0.13f, 0.18f)); // bayangan bawah
        r.Fill(p => Circle(p, bodyC + new Vector2(-2, 2), 33f), new Color(0.2f, 0.2f, 0.27f));
        r.Fill(cap, new Color(0.58f, 0.6f, 0.66f));
        r.Fill(fuse, new Color(0.86f, 0.68f, 0.4f));
        r.Fill(p => Ellipse(p, new Vector2(42, 70), new Vector2(11, 7)), new Color(1f, 1f, 1f, 0.6f));

        var s = new Vector2(106, 114);
        var orange = new Color(1f, 0.55f, 0.1f);
        for (int i = 0; i < 8; i++)
        {
            float ang = i * Mathf.PI / 4f;
            float len = i % 2 == 0 ? 13f : 9f;
            var end = s + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * len;
            r.Fill(p => Capsule(p, s, end, 2.5f), orange);
        }
        r.Fill(p => Circle(p, s, 8f), orange);
        r.Fill(p => Circle(p, s, 4.5f), new Color(1f, 0.96f, 0.6f));
        return r;
    }

    static Raster DrawFlame()
    {
        var r = new Raster(128);
        Func<Vector2, float> outer = p =>
        {
            float d = SmoothMin(Circle(p, new Vector2(64, 46), 34f), Capsule(p, new Vector2(64, 60), new Vector2(67, 114), 3f), 26f);
            d = SmoothMin(d, Capsule(p, new Vector2(42, 56), new Vector2(30, 90), 3f), 16f);
            d = SmoothMin(d, Capsule(p, new Vector2(86, 56), new Vector2(98, 84), 3f), 16f);
            return d;
        };
        r.Fill(p => outer(p) - 6f, Ink);
        r.Fill(outer, new Color(1f, 0.38f, 0.08f));
        r.Fill(p => SmoothMin(Circle(p, new Vector2(64, 42), 24f), Capsule(p, new Vector2(64, 52), new Vector2(66, 94), 2.5f), 20f),
               new Color(1f, 0.7f, 0.15f));
        r.Fill(p => SmoothMin(Circle(p, new Vector2(64, 37), 13f), Capsule(p, new Vector2(64, 44), new Vector2(65, 68), 2f), 12f),
               new Color(1f, 0.95f, 0.62f));
        return r;
    }

    static Raster DrawShoe()
    {
        var r = new Raster(128);
        Func<Vector2, float> sole = p => Box(p, new Vector2(74, 26), new Vector2(47, 9), 8f);
        Func<Vector2, float> upper = p => SmoothMin(Box(p, new Vector2(54, 54), new Vector2(25, 26), 12f),
                                                     Ellipse(p, new Vector2(94, 40), new Vector2(26, 16)), 12f);
        Func<Vector2, float> shoe = p => Mathf.Min(sole(p), upper(p));

        // Garis kecepatan di belakang sepatu
        foreach (var y in new[] { 46f, 62f, 78f })
        {
            float yy = y;
            r.Fill(p => Capsule(p, new Vector2(8, yy), new Vector2(20, yy), 3.5f) - 4f, Ink);
            r.Fill(p => Capsule(p, new Vector2(8, yy), new Vector2(20, yy), 3.5f), Color.white);
        }

        r.Fill(p => shoe(p) - 6f, Ink);
        r.Fill(upper, new Color(0.16f, 0.6f, 1f));
        r.Fill(p => Box(p, new Vector2(46, 77), new Vector2(15, 4), 3f), new Color(0.08f, 0.36f, 0.75f)); // kerah
        r.Fill(p => Capsule(p, new Vector2(46, 40), new Vector2(70, 62), 5f), Color.white);          // strip
        r.Fill(p => Capsule(p, new Vector2(72, 58), new Vector2(80, 53), 2.5f), Color.white);        // tali
        r.Fill(p => Capsule(p, new Vector2(78, 64), new Vector2(86, 57), 2.5f), Color.white);
        r.Fill(sole, new Color(0.96f, 0.96f, 0.98f));
        r.Fill(p => Box(p, new Vector2(74, 20), new Vector2(47, 3), 2f), new Color(0.75f, 0.78f, 0.85f)); // alas sol
        return r;
    }
}
