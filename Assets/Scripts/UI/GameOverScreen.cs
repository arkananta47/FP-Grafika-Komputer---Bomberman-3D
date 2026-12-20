using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Layar akhir pertandingan, muncul setelah jeda supaya animasi menang/mati terlihat.</summary>
public class GameOverScreen : MonoBehaviour
{
    public GameObject panel;
    public TMP_Text titleText;
    public TMP_Text subtitleText;
    public Image winnerPortrait;
    public float delay = 1.5f;
    public string menuScene = "MainMenu";

    void Start()
    {
        panel.SetActive(false);
        if (GameManager.Instance != null) GameManager.Instance.GameOver += OnGameOver;
    }

    void OnDestroy()
    {
        if (GameManager.Instance != null) GameManager.Instance.GameOver -= OnGameOver;
    }

    void OnGameOver(Character winner)
    {
        StartCoroutine(Show(winner));
    }

    IEnumerator Show(Character winner)
    {
        yield return new WaitForSeconds(delay);

        bool timeUp = GameManager.Instance != null && GameManager.Instance.TimeUp;
        if (winner == null)
        {
            titleText.text = "SERI";
            subtitleText.text = timeUp ? "Waktu habis sebelum ada pemenang." : "Semua terkena ledakan bersamaan.";
            winnerPortrait.gameObject.SetActive(false);
        }
        else
        {
            titleText.text = winner.displayName.ToUpper() + " MENANG!";
            subtitleText.text = "Bertahan sampai akhir.";
            winnerPortrait.gameObject.SetActive(winner.portrait != null);
            winnerPortrait.sprite = winner.portrait;
        }

        // Jingle menang hanya jika pemenangnya manusia (punya PlayerInput).
        bool humanWon = winner != null && winner.GetComponent<PlayerInput>() != null;
        AudioManager.StopMusic();
        AudioManager.Play(humanWon ? AudioManager.Sfx.Win : AudioManager.Sfx.Lose);

        panel.SetActive(true);
    }

    public void PlayAgain()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void BackToMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(menuScene);
    }
}
