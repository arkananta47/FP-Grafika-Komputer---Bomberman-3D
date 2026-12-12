using TMPro;
using UnityEngine;

/// <summary>
/// Waktu permainan di tengah atas layar (mm:ss) dengan hitung mundur dari durasi yang dipilih (2, 3, atau 5 menit).
/// - Pilihan 2 & 3 menit: semua karakter hidup mendapat speed boost saat sisa waktu 1 menit.
/// - Pilihan 5 menit: semua karakter hidup mendapat speed boost saat sisa waktu 2 menit.
/// - Jika mencapai 00:00 dan masih ada lebih dari 1 karakter hidup, masuk Overtime (minus countdown up)
///   dan arena menyempit 1 blok per menit (maksimal 2 blok / 2 menit).
/// </summary>
public class GameTimerHUD : MonoBehaviour
{
    [Header("Referensi")]
    public TMP_Text timeText;
    [Tooltip("Bagian yang berdenyut/bergetar (biasanya badge waktu).")]
    public RectTransform badge;

    [Header("Waktu")]
    [Tooltip("Hitung mundur dari roundDuration.")]
    public bool countDown = true;
    [Min(1f)] public float roundDuration = 180f;
    [Tooltip("Waktu berhenti saat pemain mati atau semua musuh mati.")]
    public bool stopOnPlayerDeath = true;

    [Header("Overtime & Penyempitan")]
    [Tooltip("Interval penyempitan arena saat overtime (detik).")]
    [Min(1f)] public float shrinkInterval = 60f;
    [Tooltip("Batas maksimum lapis penyempitan arena.")]
    [Min(1)] public int maxShrinkLayers = 2;
    [Tooltip("Mulai tampilkan peringatan visual sebelum arena menyempit (detik).")]
    [Min(0f)] public float shrinkWarningLeadTime = 5f;

    [Header("Gaya")]
    public Color normalColor = Color.white;
    public Color warningColor = new Color(1f, 0.32f, 0.25f);
    public Color speedNoticeColor = new Color(0.35f, 0.9f, 1f);
    [Tooltip("Hitung mundur: mulai peringatan saat sisa waktu kurang dari ini (detik).")]
    [Min(0f)] public float warningTime = 10f;
    [Min(1f)] public float tickScale = 1.08f;
    [Min(1f)] public float warningTickScale = 1.22f;
    [Min(0.01f)] public float tickDuration = 0.25f;

    /// <summary>Dipanggil sekali saat hitung mundur mencapai 0.</summary>
    public event System.Action TimeUp;

    public float Elapsed { get; private set; }
    public bool Running { get; private set; } = true;
    public bool IsOvertime { get; private set; }

    int lastShownKey = int.MinValue;
    float tick = -1f;
    Vector2 badgeBase;
    CharacterHealth playerHealth;
    CharacterHealth[] enemies;
    ArenaGenerator arena;
    CameraShake cameraShake;

    float speedBoostThreshold;
    bool speedBoostGranted;
    int shrinksDone;

    TMP_Text noticeText;
    float noticeTimer;
    float noticeDuration;

    void Awake()
    {
        countDown = true;
        if (MatchConfig.HasSelection)
            roundDuration = MatchConfig.DurationSeconds;
        speedBoostThreshold = MatchConfig.GetSpeedBoostThresholdSeconds(roundDuration);

        if (badge != null) badgeBase = badge.anchoredPosition;
        arena = FindAnyObjectByType<ArenaGenerator>();
        cameraShake = Camera.main != null ? Camera.main.GetComponent<CameraShake>() : FindAnyObjectByType<CameraShake>();

        var inputs = FindObjectsByType<PlayerInputController>();
        if (MatchConfig.IsMultiplayer)
        {
            var p2List = new System.Collections.Generic.List<CharacterHealth>();
            foreach (var inp in inputs)
            {
                if (!inp.enabled) continue;
                var h = inp.GetComponent<CharacterHealth>();
                if (h == null) continue;
                if (inp.Profile == PlayerInputController.InputProfile.Player2)
                    p2List.Add(h);
                else if (playerHealth == null)
                    playerHealth = h;
                else
                    p2List.Add(h);
            }
            foreach (var ai in FindObjectsByType<EnemyAIController>())
            {
                if (ai == null || !ai.enabled) continue;
                var h = ai.GetComponent<CharacterHealth>();
                if (h != null && h != playerHealth && !p2List.Contains(h)) p2List.Add(h);
            }
            enemies = p2List.ToArray();
        }
        else
        {
            foreach (var inp in inputs)
            {
                if (!inp.enabled) continue;
                playerHealth = inp.GetComponent<CharacterHealth>();
                if (playerHealth != null) break;
            }
            var ais = FindObjectsByType<EnemyAIController>();
            var aiList = new System.Collections.Generic.List<CharacterHealth>();
            foreach (var ai in ais)
            {
                if (!ai.enabled) continue;
                var h = ai.GetComponent<CharacterHealth>();
                if (h != null) aiList.Add(h);
            }
            enemies = aiList.ToArray();
        }

        CreateNoticeLabel();
    }

    void CreateNoticeLabel()
    {
        if (timeText == null || badge == null) return;
        var go = new GameObject("TimerNotice", typeof(RectTransform));
        go.layer = badge.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(badge.parent, false);
        rt.anchorMin = rt.anchorMax = badge.anchorMax;
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = badge.anchoredPosition + new Vector2(0f, -badge.sizeDelta.y - 8f);
        rt.sizeDelta = new Vector2(640f, 44f);

        noticeText = go.AddComponent<TextMeshProUGUI>();
        noticeText.font = timeText.font;
        noticeText.fontSharedMaterial = timeText.fontSharedMaterial;
        noticeText.fontSize = 32f;
        noticeText.fontStyle = FontStyles.Bold;
        noticeText.alignment = TextAlignmentOptions.Center;
        noticeText.textWrappingMode = TextWrappingModes.NoWrap;
        noticeText.raycastTarget = false;
        noticeText.alpha = 0f;
        go.SetActive(false);
    }

    void OnEnable()
    {
        if (playerHealth != null) playerHealth.Died += OnPlayerDied;
        foreach (var e in enemies) if (e != null) e.Died += OnEnemyDied;
        Refresh(force: true);
    }

    void OnDisable()
    {
        if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
        foreach (var e in enemies) if (e != null) e.Died -= OnEnemyDied;
        if (arena != null) arena.ClearShrinkWarning();
    }

    void OnEnemyDied(CharacterHealth _)
    {
        if (!MatchConfig.IsMultiplayer)
        {
            foreach (var e in enemies) if (e != null && e.IsAlive) return;
            StopTimer();
            return;
        }
        if (!HasMultipleSurvivors()) StopTimer();
    }

    void OnPlayerDied(CharacterHealth _)
    {
        if (!MatchConfig.IsMultiplayer || !HasMultipleSurvivors())
            StopTimer();
    }

    void StopTimer()
    {
        if (!stopOnPlayerDeath) return;
        Running = false;
        if (arena != null) arena.ClearShrinkWarning();
    }

    void Update()
    {
        if (Running)
        {
            Elapsed += Time.deltaTime;
            if (!IsOvertime)
            {
                float remaining = Mathf.Max(0f, roundDuration - Elapsed);
                if (!speedBoostGranted && remaining <= speedBoostThreshold)
                {
                    speedBoostGranted = true;
                    GrantSpeedBoostToAll();
                }

                if (Elapsed >= roundDuration)
                {
                    TimeUp?.Invoke();
                    if (HasMultipleSurvivors())
                    {
                        IsOvertime = true;
                        ShowNotice("OVERTIME!", warningColor, 2.5f);
                    }
                    else
                    {
                        Elapsed = roundDuration;
                        Running = false;
                    }
                }
            }
            else
            {
                UpdateOvertime();
            }
        }

        Refresh(force: false);
        Animate();
        UpdateNotice();
    }

    void UpdateOvertime()
    {
        float overtime = Mathf.Max(0f, Elapsed - roundDuration);
        int maxShrink = arena != null ? Mathf.Min(maxShrinkLayers, arena.MaxShrinkLayers) : 0;
        int targetShrink = Mathf.Min(maxShrink, Mathf.FloorToInt(overtime / shrinkInterval));

        while (shrinksDone < targetShrink)
        {
            shrinksDone++;
            if (arena != null && arena.ShrinkArena())
            {
                if (cameraShake != null) cameraShake.AddShake(0.55f);
                ShowNotice($"ARENA SHRUNK! ({shrinksDone}/{maxShrink})", warningColor, 2.5f);
            }
        }

        if (arena != null && shrinksDone < maxShrink && arena.CanShrink)
        {
            float nextShrinkAt = (shrinksDone + 1) * shrinkInterval;
            float timeLeft = nextShrinkAt - overtime;
            if (timeLeft <= shrinkWarningLeadTime)
                arena.SetShrinkWarning(timeLeft);
            else
                arena.ClearShrinkWarning();
        }
        else if (arena != null)
        {
            arena.ClearShrinkWarning();
        }
    }

    bool HasMultipleSurvivors()
    {
        int alive = 0;
        foreach (var h in CharacterHealth.All)
            if (h != null && h.IsAlive) alive++;
        return alive > 1;
    }

    void GrantSpeedBoostToAll()
    {
        foreach (var h in CharacterHealth.All)
        {
            if (h == null || !h.IsAlive) continue;
            if (h.TryGetComponent<PowerUpReceiver>(out var receiver))
                receiver.GrantPermanentSpeedBoost();
            else if (h.TryGetComponent<GridMover>(out var mover))
                mover.speedMultiplier = Mathf.Max(mover.speedMultiplier, 1.6f);
        }
        var lib = AudioManager.Library;
        if (lib != null) AudioManager.PlaySfx(lib.powerUp, 0.85f);
        ShowNotice("SPEED BOOST!", speedNoticeColor, 2.5f);
    }

    void ShowNotice(string message, Color color, float duration)
    {
        if (noticeText == null) return;
        noticeText.text = message;
        noticeText.color = color;
        noticeText.alpha = 1f;
        noticeTimer = 0f;
        noticeDuration = duration;
        noticeText.gameObject.SetActive(true);
    }

    void UpdateNotice()
    {
        if (noticeText == null || !noticeText.gameObject.activeSelf) return;
        noticeTimer += Time.unscaledDeltaTime;
        if (noticeTimer >= noticeDuration)
        {
            noticeText.gameObject.SetActive(false);
            return;
        }
        float fadeStart = noticeDuration * 0.6f;
        noticeText.alpha = noticeTimer > fadeStart
            ? Mathf.Clamp01(1f - (noticeTimer - fadeStart) / Mathf.Max(0.01f, noticeDuration - fadeStart))
            : 1f;
    }

    float ShownCountdown => Mathf.Max(0f, roundDuration - Elapsed);
    bool CountdownWarning => !IsOvertime && ShownCountdown <= warningTime;

    void Refresh(bool force)
    {
        int seconds;
        int key;
        string prefix = "";

        if (IsOvertime)
        {
            float overtime = Mathf.Max(0f, Elapsed - roundDuration);
            seconds = Mathf.FloorToInt(overtime);
            key = -(seconds + 1);
            if (seconds > 0) prefix = "-";
        }
        else
        {
            // Hitung mundur dibulatkan ke atas supaya 00:00 hanya muncul saat benar-benar habis.
            seconds = Mathf.CeilToInt(ShownCountdown);
            key = seconds;
        }

        if (!force && key == lastShownKey) return;
        if (lastShownKey != int.MinValue && Running) tick = 0f;
        lastShownKey = key;

        if (timeText != null)
        {
            // mspace: lebar digit tetap, jadi teks tidak bergeser saat angka berganti.
            timeText.text = $"{prefix}<mspace=0.62em>{seconds / 60:00}</mspace>:<mspace=0.62em>{seconds % 60:00}</mspace>";
            timeText.color = (IsOvertime || CountdownWarning) ? warningColor : normalColor;
        }
    }

    void Animate()
    {
        float s = 1f;
        Vector2 shake = Vector2.zero;
        bool warnPulse = IsOvertime || CountdownWarning;
        if (tick >= 0f)
        {
            tick += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(tick / tickDuration);
            float bump = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f)); // naik cepat, turun halus
            s = 1f + ((warnPulse ? warningTickScale : tickScale) - 1f) * bump;
            if (CountdownWarning) shake = new Vector2(Mathf.Sin(tick * 90f), Mathf.Cos(tick * 70f)) * 4f * (1f - k);
            if (k >= 1f) tick = -1f;
        }
        if (badge != null)
        {
            badge.localScale = Vector3.one * s;
            badge.anchoredPosition = badgeBase + shake;
        }
    }
}
