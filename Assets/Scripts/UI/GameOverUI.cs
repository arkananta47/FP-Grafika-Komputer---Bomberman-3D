using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menampilkan panel Game Over + tombol Restart setelah pemain mati.
/// Restart memuat ulang scene aktif (scene harus ada di Build Settings).
/// </summary>
public class GameOverUI : MonoBehaviour
{
    public GameObject panel;
    public Button restartButton;
    [Tooltip("Pemain yang dipantau. Kosong = dicari otomatis (objek dengan PlayerInputController).")]
    public CharacterHealth[] players;
    [Tooltip("Jeda setelah mati sebelum panel muncul, supaya animasi mati terlihat (detik).")]
    [Min(0f)] public float showDelay = 1.5f;

    void Awake()
    {
        if (players == null || players.Length == 0)
        {
            var input = FindAnyObjectByType<PlayerInputController>();
            if (input != null) players = new[] { input.GetComponent<CharacterHealth>() };
        }
        if (panel != null) panel.SetActive(false);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
    }

    void OnEnable()
    {
        if (players == null) return;
        foreach (var p in players) if (p != null) p.Died += OnPlayerDied;
    }

    void OnDisable()
    {
        if (players == null) return;
        foreach (var p in players) if (p != null) p.Died -= OnPlayerDied;
    }

    void OnPlayerDied(CharacterHealth player) => StartCoroutine(ShowAfterDelay());

    IEnumerator ShowAfterDelay()
    {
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
