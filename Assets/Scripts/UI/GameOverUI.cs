using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Layar akhir ronde: "GAME OVER" saat pemain mati, "YOU WIN!" saat semua musuh mati (yang lebih dulu terjadi).
/// Latar meredup, kartu hasil muncul membesar, potret karakter yang menang memantul, lalu tombol
/// Play Again (muat ulang scene) dan Main Menu. Jingle menang/kalah diputar lewat AudioManager.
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
    bool multiplayerFreeForAll;
    CharacterHealth p1Health;
    CharacterHealth p2Health;
    readonly System.Collections.Generic.List<CharacterHealth> allParticipants = new System.Collections.Generic.List<CharacterHealth>();

    /// <summary>True setelah ronde selesai (menang/kalah).</summary>
    public bool IsFinished => finished;

    void Awake()
    {
        if (MatchConfig.IsMultiplayer)
        {
            var inputs = FindObjectsByType<PlayerInputController>();
            CharacterHealth p1 = null, p2 = null;
            foreach (var inp in inputs)
            {
                if (!inp.enabled) continue;
                if (inp.Profile == PlayerInputController.InputProfile.Player2)
                    p2 = inp.GetComponent<CharacterHealth>();
                else if (p1 == null)
                    p1 = inp.GetComponent<CharacterHealth>();
            }
            p1Health = p1;
            p2Health = p2;

            var aiEnemies = new System.Collections.Generic.List<CharacterHealth>();
            foreach (var ai in FindObjectsByType<EnemyAIController>())
            {
                if (ai != null && ai.enabled)
                {
                    var h = ai.GetComponent<CharacterHealth>();
                    if (h != null && h != p1 && h != p2) aiEnemies.Add(h);
                }
            }

            multiplayerFreeForAll = aiEnemies.Count > 0;
            if ((players == null || players.Length == 0) && p1 != null) players = new[] { p1 };
            if (enemies == null || enemies.Length == 0)
            {
                var enemyList = new System.Collections.Generic.List<CharacterHealth>();
                if (p2 != null) enemyList.Add(p2);
                enemyList.AddRange(aiEnemies);
                enemies = enemyList.ToArray();
            }

            if (p1 != null) allParticipants.Add(p1);
            if (p2 != null) allParticipants.Add(p2);
            allParticipants.AddRange(aiEnemies);
        }
        else
        {
            if (players == null || players.Length == 0)
            {
                var input = FindAnyObjectByType<PlayerInputController>();
                if (input != null) players = new[] { input.GetComponent<CharacterHealth>() };
            }
            if (enemies == null || enemies.Length == 0)
            {
                var ais = FindObjectsByType<EnemyAIController>();
                var aiList = new System.Collections.Generic.List<CharacterHealth>();
                foreach (var ai in ais)
                {
                    if (ai == null || !ai.enabled) continue;
                    var h = ai.GetComponent<CharacterHealth>();
                    if (h != null) aiList.Add(h);
                }
                enemies = aiList.ToArray();
            }
        }
        if (panel != null) panel.SetActive(false);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        if (menuButton != null) menuButton.onClick.AddListener(MainMenu);
    }

    void OnEnable()
    {
        if (players != null) foreach (var p in players) if (p != null) p.Died += OnPlayerDied;
        if (enemies != null) foreach (var e in enemies) if (e != null) e.Died += OnEnemyDied;
    }

    void OnDisable()
    {
        if (players != null) foreach (var p in players) if (p != null) p.Died -= OnPlayerDied;
        if (enemies != null) foreach (var e in enemies) if (e != null) e.Died -= OnEnemyDied;
    }

    void OnPlayerDied(CharacterHealth player)
    {
        if (multiplayerFreeForAll) { CheckMultiplayerFreeForAll(); return; }
        Finish(false);
    }

    void OnEnemyDied(CharacterHealth enemy)
    {
        if (multiplayerFreeForAll) { CheckMultiplayerFreeForAll(); return; }
        foreach (var e in enemies) if (e != null && e.IsAlive) return;
        Finish(true);
    }

    void CheckMultiplayerFreeForAll()
    {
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

        bool p1Won = lastAlive != null && lastAlive == p1Health;
        bool p2Won = lastAlive != null && lastAlive == p2Health;
        FinishMultiplayerResult(p1Won, p2Won);
    }

    void Finish(bool won)
    {
        if (finished) return;
        finished = true;
        // Yang menang tidak bisa mati lagi oleh sisa bom setelah ronde selesai.
        foreach (var h in won ? players : enemies)
            if (h != null) h.enabled = false;
        StartCoroutine(Show(won, MatchConfig.IsMultiplayer && !won));
    }

    void FinishMultiplayerResult(bool p1Won, bool p2Won)
    {
        if (finished) return;
        finished = true;
        foreach (var h in allParticipants)
            if (h != null && h.IsAlive) h.enabled = false;
        StartCoroutine(Show(p1Won, p2Won));
    }

    IEnumerator Show(bool won, bool p2Won = false)
    {
        yield return new WaitForSeconds(showDelay);

        bool multiplayer = MatchConfig.IsMultiplayer;
        bool humanWonInMulti = multiplayer && (won || p2Won);
        var lib = AudioManager.Library;
        if (lib != null) AudioManager.PlayJingle((humanWonInMulti || (!multiplayer && won)) ? lib.win : lib.lose);

        if (title != null)
            title.text = multiplayer
                ? (won ? p1WinText : p2Won ? p2WinText : loseText)
                : (won ? winText : loseText);
        if (ribbon != null)
            ribbon.color = (humanWonInMulti || (!multiplayer && won)) ? winColor : loseColor;
        if (portrait != null)
        {
            portrait.sprite = won ? playerPortrait : enemyPortrait;
            portrait.enabled = portrait.sprite != null;
        }
        if (subtitle != null)
        {
            var timer = FindAnyObjectByType<GameTimerHUD>();
            string time = timer != null ? FormatTime(timer.Elapsed) : null;
            string sub = multiplayer
                ? (won ? p1WinSubtitle : p2Won ? p2WinSubtitle : loseSubtitle)
                : (won ? winSubtitle : loseSubtitle);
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
