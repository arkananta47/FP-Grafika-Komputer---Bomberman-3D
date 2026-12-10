using TMPro;
using UnityEngine;

/// <summary>
/// Waktu permainan di tengah atas layar (mm:ss). Default menghitung naik sejak scene dimulai dan berhenti saat
/// pemain atau semua musuh mati. Opsi hitung mundur: angka berubah merah dan bergetar di detik-detik terakhir, lalu berhenti di 00:00
/// dan memicu <see cref="TimeUp"/> (belum ada aturan game yang memakainya).
/// Setiap pergantian detik, label berdenyut kecil.
/// </summary>
public class GameTimerHUD : MonoBehaviour
{
    [Header("Referensi")]
    public TMP_Text timeText;
    [Tooltip("Bagian yang berdenyut/bergetar (biasanya badge waktu).")]
    public RectTransform badge;

    [Header("Waktu")]
    [Tooltip("Hitung mundur dari roundDuration. Mati = hitung naik dari 0.")]
    public bool countDown = false;
    [Min(1f)] public float roundDuration = 180f;
    [Tooltip("Waktu berhenti saat pemain mati atau semua musuh mati.")]
    public bool stopOnPlayerDeath = true;

    [Header("Gaya")]
    public Color normalColor = Color.white;
    public Color warningColor = new Color(1f, 0.32f, 0.25f);
    [Tooltip("Hitung mundur: mulai peringatan saat sisa waktu kurang dari ini (detik).")]
    [Min(0f)] public float warningTime = 10f;
    [Min(1f)] public float tickScale = 1.08f;
    [Min(1f)] public float warningTickScale = 1.22f;
    [Min(0.01f)] public float tickDuration = 0.25f;

    /// <summary>Dipanggil sekali saat hitung mundur mencapai 0.</summary>
    public event System.Action TimeUp;

    public float Elapsed { get; private set; }
    public bool Running { get; private set; } = true;

    int lastShownSecond = -1;
    float tick = -1f;
    Vector2 badgeBase;
    CharacterHealth playerHealth;
    CharacterHealth[] enemies;

    void Awake()
    {
        if (badge != null) badgeBase = badge.anchoredPosition;
        var input = FindAnyObjectByType<PlayerInputController>();
        if (input != null) playerHealth = input.GetComponent<CharacterHealth>();
        var ais = FindObjectsByType<EnemyAIController>(FindObjectsSortMode.None);
        enemies = new CharacterHealth[ais.Length];
        for (int i = 0; i < ais.Length; i++) enemies[i] = ais[i].GetComponent<CharacterHealth>();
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
    }

    void OnEnemyDied(CharacterHealth _)
    {
        foreach (var e in enemies) if (e != null && e.IsAlive) return;
        if (stopOnPlayerDeath) Running = false;
    }

    void OnPlayerDied(CharacterHealth _)
    {
        if (stopOnPlayerDeath) Running = false;
    }

    void Update()
    {
        if (Running)
        {
            Elapsed += Time.deltaTime;
            if (countDown && Elapsed >= roundDuration)
            {
                Elapsed = roundDuration;
                Running = false;
                TimeUp?.Invoke();
            }
        }
        Refresh(force: false);
        Animate();
    }

    float Shown => countDown ? Mathf.Max(0f, roundDuration - Elapsed) : Elapsed;
    bool Warning => countDown && Shown <= warningTime;

    void Refresh(bool force)
    {
        // Hitung mundur dibulatkan ke atas supaya 00:00 hanya muncul saat benar-benar habis.
        int seconds = countDown ? Mathf.CeilToInt(Shown) : Mathf.FloorToInt(Shown);
        if (!force && seconds == lastShownSecond) return;
        if (lastShownSecond >= 0 && Running) tick = 0f;
        lastShownSecond = seconds;

        if (timeText != null)
        {
            // mspace: lebar digit tetap, jadi teks tidak bergeser saat angka berganti.
            timeText.text = $"<mspace=0.62em>{seconds / 60:00}</mspace>:<mspace=0.62em>{seconds % 60:00}</mspace>";
            timeText.color = Warning ? warningColor : normalColor;
        }
    }

    void Animate()
    {
        float s = 1f;
        Vector2 shake = Vector2.zero;
        if (tick >= 0f)
        {
            tick += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(tick / tickDuration);
            float bump = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f)); // naik cepat, turun halus
            s = 1f + ((Warning ? warningTickScale : tickScale) - 1f) * bump;
            if (Warning) shake = new Vector2(Mathf.Sin(tick * 90f), Mathf.Cos(tick * 70f)) * 4f * (1f - k);
            if (k >= 1f) tick = -1f;
        }
        if (badge != null)
        {
            badge.localScale = Vector3.one * s;
            badge.anchoredPosition = badgeBase + shake;
        }
    }
}
