using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD power-up di pojok kiri atas (tersusun vertikal): jumlah bom (tersedia/maksimal), jarak ledakan, dan sisa
/// waktu speed boost sebagai lingkaran pie yang menyusut.
/// Semua angka dibaca dari komponen Player (BombPlacer & PowerUpReceiver) saat event-nya terpicu;
/// HUD tidak menyimpan salinan nilai gameplay. Hitung mundur speed dibaca langsung dari
/// <see cref="PowerUpReceiver.SpeedBoostRemaining"/> selama efek aktif.
/// Restart memuat ulang scene, jadi HUD otomatis mulai lagi dari nilai awal Player.
/// </summary>
public class PowerUpHUD : MonoBehaviour
{
    [Header("Sumber data (kosong = Player dengan PlayerInputController)")]
    [Tooltip("Karakter yang ditampilkan (pemain atau musuh). Kosong = pemain.")]
    public GameObject target;
    public BombPlacer bombPlacer;
    public PowerUpReceiver receiver;

    [Header("Bom")]
    public RectTransform bombCard;
    public TMP_Text bombText;

    [Header("Jarak ledakan")]
    public RectTransform rangeCard;
    public TMP_Text rangeText;

    [Header("Speed")]
    public RectTransform speedCard;
    public CanvasGroup speedGroup;
    public TMP_Text speedText;
    [Tooltip("Lingkaran pie sisa waktu (Image Filled, Radial 360). fillAmount = sisa / durasi.")]
    public Image speedPie;
    public Color speedPieColor = new Color(0.35f, 0.85f, 1f);
    [Tooltip("Warna pie saat sisa waktu di bawah blinkWarningTime.")]
    public Color speedPieWarningColor = new Color(1f, 0.55f, 0.15f);
    [Tooltip("Teks saat speed boost tidak aktif.")]
    public string speedInactiveText = "-";

    [Header("Gaya")]
    [Tooltip("Transparansi kartu speed saat tidak aktif.")]
    [Range(0f, 1f)] public float inactiveAlpha = 0.35f;
    [Tooltip("Mulai berkedip saat sisa waktu kurang dari ini (detik).")]
    [Min(0f)] public float blinkWarningTime = 3f;
    [Tooltip("Kecepatan kedip (kali per detik).")]
    [Min(0.1f)] public float blinkRate = 4f;
    [Tooltip("Transparansi minimum saat berkedip.")]
    [Range(0f, 1f)] public float blinkMinAlpha = 0.3f;
    [Tooltip("Skala maksimum efek membesar saat nilai bertambah.")]
    [Min(1f)] public float popScale = 1.25f;
    [Tooltip("Lama efek membesar (detik).")]
    [Min(0.01f)] public float popDuration = 0.3f;

    [HideInInspector] public bool isExtraSlotPanel;

    int lastMaxBombs = -1, lastRange = -1;
    float bombPop = -1f, rangePop = -1f, speedPop = -1f;

    void Awake()
    {
        if (target == null && !isExtraSlotPanel)
        {
            var input = FindAnyObjectByType<PlayerInputController>();
            if (input != null) target = input.gameObject;
        }
        BindTarget(target);
    }

    public void BindTarget(GameObject newTarget)
    {
        if (bombPlacer != null) bombPlacer.StatsChanged -= OnStatsChanged;
        if (receiver != null) receiver.SpeedBoostChanged -= OnSpeedBoostChanged;

        target = newTarget;
        bombPlacer = target != null ? target.GetComponent<BombPlacer>() : null;
        receiver = target != null ? target.GetComponent<PowerUpReceiver>() : null;

        if (isActiveAndEnabled)
        {
            if (bombPlacer != null) bombPlacer.StatsChanged += OnStatsChanged;
            if (receiver != null) receiver.SpeedBoostChanged += OnSpeedBoostChanged;
            lastMaxBombs = lastRange = -1;
            if (bombPlacer != null) OnStatsChanged(bombPlacer);
            RefreshSpeed();
        }
    }

    void Start()
    {
        if (target == null) return;
        UpdateTagLabel();

        if (!isExtraSlotPanel && gameObject.name == "EnemyPanel" && MatchConfig.SelectedPlayerCount > 2)
            SpawnExtraOpponentPanels();
    }

    void UpdateTagLabel()
    {
        var tagTr = transform.Find("Portrait/Tag") as RectTransform;
        if (tagTr == null) return;
        var tagTxt = tagTr.GetComponentInChildren<TMP_Text>();
        if (tagTxt == null) return;

        if (MatchConfig.IsMultiplayer && target.TryGetComponent<PlayerInputController>(out var input))
        {
            tagTxt.text = input.Profile == PlayerInputController.InputProfile.Player2 ? "P2" : "P1";
        }
        else if (target.TryGetComponent<EnemyAIController>(out var ai) && ai.enabled)
        {
            tagTr.sizeDelta = new Vector2(Mathf.Max(tagTr.sizeDelta.x, 128f), tagTr.sizeDelta.y);
            tagTxt.text = ai.slotIndex >= 2
                ? $"CPU {ai.slotIndex} ({ai.DifficultyLabel})"
                : MatchConfig.SelectedPlayerCount > 2 ? $"CPU 1 ({ai.DifficultyLabel})" : $"CPU ({ai.DifficultyLabel})";

            var tagImg = tagTr.GetComponent<Image>();
            if (tagImg != null && ai.slotIndex >= 2)
                tagImg.color = MatchArenaSetup.GetSlotColor(ai.slotIndex);
        }
    }

    void SpawnExtraOpponentPanels()
    {
        var ais = FindObjectsByType<EnemyAIController>();
        foreach (var ai in ais)
        {
            if (ai == null || !ai.enabled || ai.slotIndex < 2) continue;

            var cloneGo = Instantiate(gameObject, transform.parent);
            cloneGo.name = $"EnemyPanel_{ai.slotIndex + 1}";
            var cloneHud = cloneGo.GetComponent<PowerUpHUD>();
            cloneHud.isExtraSlotPanel = true;
            cloneHud.BindTarget(ai.gameObject);

            var rt = (RectTransform)cloneGo.transform;
            if (ai.slotIndex == 2)
            {
                // Slot 2 (CPU 2): pojok kanan bawah (potret di bawah kartu, sejajar PlayerPanel)
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-24f, 24f);
                var portraitTr = cloneGo.transform.Find("Portrait");
                if (portraitTr != null) portraitTr.SetAsLastSibling();
                if (cloneGo.TryGetComponent<VerticalLayoutGroup>(out var vlg))
                {
                    vlg.childAlignment = TextAnchor.LowerRight;
                    vlg.spacing = 12f;
                }
                var powerUpsTr = cloneGo.transform.Find("PowerUps");
                if (powerUpsTr != null && powerUpsTr.TryGetComponent<VerticalLayoutGroup>(out var pvlg))
                    pvlg.childAlignment = TextAnchor.LowerRight;
            }
            else
            {
                // Slot 3 (CPU 3): pojok kiri atas di bawah tombol Pause
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(24f, -124f);
                if (cloneGo.TryGetComponent<VerticalLayoutGroup>(out var vlg))
                    vlg.childAlignment = TextAnchor.UpperLeft;
                var powerUpsTr = cloneGo.transform.Find("PowerUps");
                if (powerUpsTr != null && powerUpsTr.TryGetComponent<VerticalLayoutGroup>(out var pvlg))
                    pvlg.childAlignment = TextAnchor.UpperLeft;
            }
            rt.localScale = Vector3.one * 0.85f;
        }
    }

    void OnEnable()
    {
        if (bombPlacer != null) bombPlacer.StatsChanged += OnStatsChanged;
        if (receiver != null) receiver.SpeedBoostChanged += OnSpeedBoostChanged;
        lastMaxBombs = lastRange = -1; // tampilan awal tanpa efek membesar
        if (bombPlacer != null) OnStatsChanged(bombPlacer);
        RefreshSpeed();
    }

    void OnDisable()
    {
        if (bombPlacer != null) bombPlacer.StatsChanged -= OnStatsChanged;
        if (receiver != null) receiver.SpeedBoostChanged -= OnSpeedBoostChanged;
    }

    void OnStatsChanged(BombPlacer placer)
    {
        if (bombText != null) bombText.text = placer.AvailableBombs + "/" + placer.maxBombs;
        if (rangeText != null) rangeText.text = placer.bombRange.ToString();

        if (lastMaxBombs >= 0 && placer.maxBombs > lastMaxBombs) bombPop = 0f;
        if (lastRange >= 0 && placer.bombRange > lastRange) rangePop = 0f;
        lastMaxBombs = placer.maxBombs;
        lastRange = placer.bombRange;
    }

    void OnSpeedBoostChanged(bool active)
    {
        if (active) speedPop = 0f; // mulai atau diulang
        RefreshSpeed();
    }

    void Update()
    {
        RefreshSpeed();
        Animate(bombCard, ref bombPop);
        Animate(rangeCard, ref rangePop);
        Animate(speedCard, ref speedPop);
    }

    void RefreshSpeed()
    {
        bool timed = receiver != null && receiver.SpeedBoostRemaining > 0f;
        bool perm = receiver != null && receiver.HasPermanentSpeedBoost;
        bool active = timed || perm;
        float remaining = timed ? receiver.SpeedBoostRemaining : 0f;
        float duration = receiver != null ? Mathf.Max(0.01f, receiver.SpeedBoostDuration) : 1f;

        if (speedText != null)
            speedText.text = timed ? Mathf.CeilToInt(remaining).ToString() : perm ? "ON" : speedInactiveText;

        if (speedPie != null)
        {
            speedPie.fillAmount = timed ? Mathf.Clamp01(remaining / duration) : perm ? 1f : 0f;
            speedPie.color = timed && !perm && remaining <= blinkWarningTime ? speedPieWarningColor : speedPieColor;
            speedPie.enabled = active;
        }

        if (speedGroup != null)
        {
            float alpha = 1f;
            if (!active) alpha = inactiveAlpha;
            else if (timed && !perm && remaining <= blinkWarningTime)
            {
                // Kedip halus (cosinus) antara 1 dan blinkMinAlpha.
                float wave = 0.5f + 0.5f * Mathf.Cos(Time.time * blinkRate * Mathf.PI * 2f);
                alpha = Mathf.Lerp(blinkMinAlpha, 1f, wave);
            }
            speedGroup.alpha = alpha;
        }
    }

    void Animate(RectTransform card, ref float t)
    {
        if (card == null) return;
        if (t < 0f) { card.localScale = Vector3.one; return; }
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / popDuration);
        // Naik cepat lalu turun halus: sin(pi*k) dengan puncak di awal.
        float s = 1f + (popScale - 1f) * Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f));
        card.localScale = Vector3.one * s;
        if (k >= 1f) { t = -1f; card.localScale = Vector3.one; }
    }
}
