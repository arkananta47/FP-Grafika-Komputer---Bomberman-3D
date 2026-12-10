using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menampilkan panel akhir ronde + tombol Restart: "GAME OVER" saat pemain mati, "YOU WIN!" saat semua musuh mati.
/// Yang terjadi lebih dulu yang dipakai.
/// Restart memuat ulang scene aktif (scene harus ada di Build Settings).
/// </summary>
public class GameOverUI : MonoBehaviour
{
    public GameObject panel;
    public Button restartButton;
    [Tooltip("Pemain yang dipantau. Kosong = dicari otomatis (objek dengan PlayerInputController).")]
    public CharacterHealth[] players;
    [Tooltip("Musuh yang dipantau. Kosong = dicari otomatis (objek dengan EnemyAIController).")]
    public CharacterHealth[] enemies;
    [Tooltip("Teks judul panel (diganti sesuai hasil).")]
    public Text title;
    public string loseText = "GAME OVER";
    public string winText = "YOU WIN!";
    public Color winColor = new Color(1f, 0.85f, 0.25f);
    [Tooltip("Jeda setelah mati sebelum panel muncul, supaya animasi mati terlihat (detik).")]
    [Min(0f)] public float showDelay = 1.5f;

    void Awake()
    {
        if (players == null || players.Length == 0)
        {
            var input = FindAnyObjectByType<PlayerInputController>();
            if (input != null) players = new[] { input.GetComponent<CharacterHealth>() };
        }
        if (enemies == null || enemies.Length == 0)
        {
            var ais = FindObjectsByType<EnemyAIController>(FindObjectsSortMode.None);
            enemies = new CharacterHealth[ais.Length];
            for (int i = 0; i < ais.Length; i++) enemies[i] = ais[i].GetComponent<CharacterHealth>();
        }
        if (title == null && panel != null)
        {
            var t = panel.transform.Find("Title");
            if (t != null) title = t.GetComponent<Text>();
        }
        if (panel != null) panel.SetActive(false);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
    }

    bool finished;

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

    void OnPlayerDied(CharacterHealth player) => Finish(false);

    void OnEnemyDied(CharacterHealth enemy)
    {
        foreach (var e in enemies) if (e != null && e.IsAlive) return;
        Finish(true);
    }

    void Finish(bool won)
    {
        if (finished) return;
        finished = true;
        // Yang menang tidak bisa mati lagi oleh sisa bom setelah ronde selesai.
        foreach (var h in won ? players : enemies)
            if (h != null) h.enabled = false;
        StartCoroutine(ShowAfterDelay(won));
    }

    IEnumerator ShowAfterDelay(bool won)
    {
        if (title != null)
        {
            title.text = won ? winText : loseText;
            if (won) title.color = winColor;
        }
        yield return new WaitForSeconds(showDelay);
        if (panel != null) panel.SetActive(true);
        if (restartButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(restartButton.gameObject);
    }

    public void Restart()
    {
        var scene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(scene.buildIndex >= 0 ? scene.buildIndex : 0);
    }
}
