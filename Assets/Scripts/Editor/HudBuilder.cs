using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Membuat aset & objek HUD power-up: ikon PNG (bom, api, sepatu) dan sprite panel bersudut bulat yang digambar
/// lewat script (SDF + anti-alias), material TMP dengan outline, lalu Canvas "HUD" di scene aktif.
/// Menu: Tools → Bomberman → Build HUD. Menjalankan ulang MENIMPA ikon & mengganti objek HUD di scene.
/// </summary>
public static class HudBuilder
{
    const string Dir = "Assets/UI/HUD";
    const string PanelPath = Dir + "/UI_Panel.png";
    const string BombIconPath = Dir + "/Icon_Bomb.png";
    const string FlameIconPath = Dir + "/Icon_Flame.png";
    const string ShoeIconPath = Dir + "/Icon_Shoe.png";
    const string TextMatPath = Dir + "/HUD_Text_Outline.mat";
    const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    /// <summary>Tinggi area HUD (unit referensi 1080p) — dipakai untuk CameraFit.topInset.</summary>
    public const float ReservedHeight = 132f;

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
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (font == null)
        {
            Debug.LogError("HudBuilder: font TMP tidak ditemukan. Import TMP Essential Resources dulu.");
            return;
        }
        var textMat = MakeTextMaterial(font);
        BuildScene(panel, bomb, flame, shoe, font, textMat);
    }

    // ---------- Scene ----------

    static void BuildScene(Sprite panel, Sprite bomb, Sprite flame, Sprite shoe, TMP_FontAsset font, Material textMat)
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

        var bar = NewRect("TopBar", root.transform);
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.anchoredPosition = new Vector2(0f, -14f);
        var layout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 22f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var fitter = bar.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var hud = root.AddComponent<PowerUpHUD>();

        var bombCard = NewCard("BombCard", bar, panel, 250f);
        NewIcon(bombCard, bomb);
        hud.bombCard = bombCard;
        hud.bombText = NewText(bombCard, font, textMat, "1/1", new Vector2(104, 0), new Vector2(-14, 0));

        var rangeCard = NewCard("RangeCard", bar, panel, 200f);
        NewIcon(rangeCard, flame);
        hud.rangeCard = rangeCard;
        hud.rangeText = NewText(rangeCard, font, textMat, "2", new Vector2(104, 0), new Vector2(-14, 0));

        var speedCard = NewCard("SpeedCard", bar, panel, 300f);
        NewIcon(speedCard, shoe);
        hud.speedCard = speedCard;
        hud.speedGroup = speedCard.gameObject.AddComponent<CanvasGroup>();
        hud.speedGroup.alpha = hud.inactiveAlpha;
        hud.speedText = NewText(speedCard, font, textMat, "-", new Vector2(104, 34), new Vector2(-16, -4));

        var barBg = NewRect("BarBg", speedCard);
        barBg.anchorMin = new Vector2(0f, 0f);
        barBg.anchorMax = new Vector2(1f, 0f);
        barBg.offsetMin = new Vector2(104f, 16f);
        barBg.offsetMax = new Vector2(-18f, 34f);
        var bgImg = barBg.gameObject.AddComponent<Image>();
        bgImg.sprite = panel;
        bgImg.type = Image.Type.Sliced;
        bgImg.pixelsPerUnitMultiplier = 3f;
        bgImg.color = new Color(0f, 0f, 0f, 0.55f);
        bgImg.raycastTarget = false;

        var fill = NewRect("Fill", barBg);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = new Vector2(2f, 2f);
        fill.offsetMax = new Vector2(-2f, -2f);
        var fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.sprite = panel;
        fillImg.type = Image.Type.Sliced;
        fillImg.pixelsPerUnitMultiplier = 3.5f;
        fillImg.color = new Color(0.35f, 0.85f, 1f, 1f);
        fillImg.raycastTarget = false;
        hud.speedBarFill = fill;
        fill.gameObject.SetActive(false);

        // Kamera: sisakan ruang HUD di atas.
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
        rt.sizeDelta = new Vector2(width, 104f);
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
        rt.anchoredPosition = new Vector2(14f, 0f);
        rt.sizeDelta = new Vector2(82f, 82f);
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
        t.fontSize = 60f;
        t.enableAutoSizing = true;
        t.fontSizeMin = 30f;
        t.fontSizeMax = 60f;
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
