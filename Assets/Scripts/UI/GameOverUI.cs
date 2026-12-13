using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Layar akhir ronde berbasis Last Man Standing:
/// - 1P vs AI: ronde berlanjut hingga tersisa maksimal 1 karakter hidup (jika P1 gugur dan masih ada 2+ CPU,
///   pertarungan komputer vs komputer tetap ditunggu sampai selesai).
/// - Local Multiplayer: ronde berlanjut hingga tersisa maksimal 1 karakter hidup di antara P1, P2, dan AI.
/// </summary>
public class GameOverUI : MonoBehaviour
{
    [Header("Objek")]
    [Tooltip("Root layar akhir (diaktifkan saat ronde selesai).")]
    public GameObject panel;
    [Tooltip("Latar gelap (alpha dianimasikan).")]
    public CanvasGroup overlay;
    [Tooltip("Kartu hasil (dianimasikan membesar).")]
    public RectTransform card;
    public Image ribbon;
    public TMP_Text title;
    public TMP_Text subtitle;
    public Image portrait;
    public Button restartButton;
    public Button menuButton;

    [Header("Isi")]
    public Sprite playerPortrait;
    public Sprite enemyPortrait;
    public string loseText = "GAME OVER";
    public string winText = "YOU WIN!";
    public string loseSubtitle = "The CPU got you!";
    public string winSubtitle = "Island champion!";
    public string p1WinText = "PLAYER 1 WINS!";
    public string p2WinText = "PLAYER 2 WINS!";
    public string p1WinSubtitle = "Player 1 is the champion!";
    public string p2WinSubtitle = "Player 2 is the champion!";
    public string drawText = "DRAW!";
    public string drawSubtitle = "No survivors left!";
    public Color loseColor = new Color(0.42f, 0.45f, 0.62f);
    public Color winColor = new Color(1f, 0.75f, 0.15f);
    [Tooltip("Nama scene main menu (harus ada di Build Settings).")]
    public string menuSceneName = AudioManager.MenuSceneName;

    [Header("Karakter")]
    [Tooltip("Pemain yang dipantau. Kosong = dicari otomatis (objek dengan PlayerInputController).")]
    public CharacterHealth[] players;
    [Tooltip("Musuh yang dipantau. Kosong = dicari otomatis (objek dengan EnemyAIController).")]
    public CharacterHealth[] enemies;

    [Header("Animasi")]
    [Tooltip("Jeda setelah mati sebelum layar muncul, supaya animasi mati terlihat (detik).")]
    [Min(0f)] public float showDelay = 1.2f;
    [Min(0.01f)] public float overlayFadeTime = 0.3f;
    [Min(0.01f)] public float cardPopTime = 0.5f;

    bool finished;
    bool pendingCheck;
    bool participantsResolved;
    bool subscribed;
    int aiCount;
    CharacterHealth p1Health;
    CharacterHealth p2Health;
    readonly List<CharacterHealth> allParticipants = new List<CharacterHealth>();

    /// <summary>True setelah ronde selesai (menang/kalah).</summary>
    public bool IsFinished => finished;

    void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        if (menuButton != null) menuButton.onClick.AddListener(MainMenu);
    }

    void Start()
    {
        ResolveParticipants();
        SubscribeParticipants();
        EvaluateRoundEnd();
    }

    void OnEnable()
    {
        if (participantsResolved) SubscribeParticipants();
    }

    void OnDisable() => UnsubscribeParticipants();

    void ResolveParticipants()
    {
        if (participantsResolved) return;
        participantsResolved = true;

        p1Health = null;
        p2Health = null;
        aiCount = 0;
        allParticipants.Clear();

        foreach (var inp in FindObjectsByType<PlayerInputController>())
        {
            if (inp == null || !inp.enabled) continue;
            var h = inp.GetComponent<CharacterHealth>();
            if (h == null) continue;

            if (MatchConfig.IsMultiplayer && inp.Profile == PlayerInputController.InputProfile.Player2)
                p2Health = h;
            else if (p1Health == null)
                p1Health = h;

            AddUniqueParticipant(h);
        }

        foreach (var ai in FindObjectsByType<EnemyAIController>())
        {
            if (ai == null || !ai.enabled) continue;
            var h = ai.GetComponent<CharacterHealth>();
            if (h == null) continue;

            if (AddUniqueParticipant(h)) aiCount++;
        }

        if (players != null)
        {
            foreach (var p in players)
            {
                if (p == null) continue;
                if (p1Health == null) p1Health = p;
                AddUniqueParticipant(p);
            }
        }

        if (enemies != null)
        {
            foreach (var e in enemies)
            {
                if (e == null) continue;
                if (AddUniqueParticipant(e) && e != p1Health && e != p2Health) aiCount++;
            }
        }
    }

    bool AddUniqueParticipant(CharacterHealth h)
    {
        if (h == null || allParticipants.Contains(h)) return false;
        allParticipants.Add(h);
        return true;
    }

    void SubscribeParticipants()
    {
        if (subscribed) return;
        subscribed = true;
        foreach (var h in allParticipants)
            if (h != null) h.Died += OnParticipantDied;
    }

    void UnsubscribeParticipants()
    {
        if (!subscribed) return;
        subscribed = false;
        foreach (var h in allParticipants)
            if (h != null) h.Died -= OnParticipantDied;
    }

    void OnParticipantDied(CharacterHealth _)
    {
        if (finished) return;
        // Tunda evaluasi ke LateUpdate agar kematian bersamaan di 1 frame diproses serentak (seri/draw).
        pendingCheck = true;
    }

    void LateUpdate()
    {
        if (!pendingCheck || finished) return;
        pendingCheck = false;
        EvaluateRoundEnd();
    }

    void EvaluateRoundEnd()
    {
        if (finished || allParticipants.Count == 0) return;

        int alive = 0;
        CharacterHealth lastAlive = null;
        foreach (var h in allParticipants)
        {
            if (h != null && h.IsAlive)
            {
                alive++;
                lastAlive = h;
            }
        }

        if (alive > 1) return;

        finished = true;
        // Yang menang tidak bisa mati lagi oleh sisa bom setelah ronde selesai.
        if (lastAlive != null) lastAlive.enabled = false;
        StartCoroutine(Show(lastAlive));
    }

    IEnumerator Show(CharacterHealth winner)
    {
        yield return new WaitForSeconds(showDelay);

        bool multiplayer = MatchConfig.IsMultiplayer;
        bool p1Won = winner != null && winner == p1Health;
        bool p2Won = multiplayer && winner != null && winner == p2Health;
        bool isDraw = winner == null;
        bool humanWon = p1Won || p2Won;

        var lib = AudioManager.Library;
        if (lib != null) AudioManager.PlayJingle(humanWon ? lib.win : lib.lose);

        if (title != null)
        {
            if (isDraw)
                title.text = drawText;
            else if (multiplayer)
                title.text = p1Won ? p1WinText : p2Won ? p2WinText : loseText;
            else
                title.text = p1Won ? winText : loseText;
        }

        if (ribbon != null)
            ribbon.color = humanWon ? winColor : loseColor;

        if (portrait != null)
        {
            portrait.sprite = p1Won ? playerPortrait : enemyPortrait;
            portrait.enabled = portrait.sprite != null;
        }

        if (subtitle != null)
        {
            var timer = FindAnyObjectByType<GameTimerHUD>();
            string time = timer != null ? FormatTime(timer.Elapsed) : null;
            string sub;
            if (isDraw)
                sub = drawSubtitle;
            else if (multiplayer)
                sub = p1Won ? p1WinSubtitle : p2Won ? p2WinSubtitle : $"{GetCpuLabel(winner)} wins the match!";
            else if (p1Won)
                sub = winSubtitle;
            else
                sub = aiCount > 1 ? $"{GetCpuLabel(winner)} wins the match!" : loseSubtitle;

            subtitle.text = sub + (time != null ? "\nTIME  " + time : "");
        }

        if (panel != null) panel.SetActive(true);
        if (restartButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(restartButton.gameObject);

        // Latar meredup + kartu membesar (ease-out back) + potret memantul.
        float total = Mathf.Max(overlayFadeTime, cardPopTime) + 0.4f;
        for (float t = 0f; t <= total; t += Time.unscaledDeltaTime)
        {
            if (overlay != null) overlay.alpha = Mathf.Clamp01(t / overlayFadeTime);
            if (card != null) card.localScale = Vector3.one * MainMenuUI.EaseOutBack(t / cardPopTime, 0.4f);
            if (portrait != null)
            {
                float k = Mathf.Clamp01((t - cardPopTime * 0.5f) / 0.5f);
                float bounce = Mathf.Sin(k * Mathf.PI * 2.5f) * (1f - k) * 0.18f;
                portrait.rectTransform.localScale = Vector3.one * (k <= 0f ? 0f : 1f + bounce);
            }
            yield return null;
        }
        if (overlay != null) overlay.alpha = 1f;
        if (card != null) card.localScale = Vector3.one;
        if (portrait != null) portrait.rectTransform.localScale = Vector3.one;
    }

    string GetCpuLabel(CharacterHealth winner)
    {
        if (winner != null && winner.TryGetComponent<EnemyAIController>(out var ai))
        {
            if (ai.slotIndex >= 2) return $"CPU {ai.slotIndex}";
            return aiCount > 1 ? "CPU 1" : "CPU";
        }
        return "CPU";
    }

    static string FormatTime(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return $"{s / 60:00}:{s % 60:00}";
    }

    public void Restart()
    {
        var scene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(scene.buildIndex >= 0 ? scene.buildIndex : 0);
    }

    public void MainMenu() => SceneManager.LoadScene(menuSceneName);
}
