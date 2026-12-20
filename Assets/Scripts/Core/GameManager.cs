using System.Collections.Generic;
using UnityEngine;

/// <summary>Mengatur waktu pertandingan dan menentukan pemenang.</summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public readonly List<Character> characters = new List<Character>();

    public bool IsOver { get; private set; }

    [Tooltip("Lama pertandingan (detik). Jika habis dan masih ada lebih dari satu karakter hidup, hasilnya seri.")]
    public float matchDuration = 180f;

    public float TimeLeft { get; private set; }

    public bool TimeUp { get; private set; }

    /// <summary>Argumen = pemenang, atau null jika seri.</summary>
    public event System.Action<Character> GameOver;

    bool deathThisFrame;

    void Awake()
    {
        Instance = this;
        TimeLeft = matchDuration;
    }

    void Update()
    {
        if (IsOver) return;
        TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
        if (TimeLeft > 0f) return;

        IsOver = true;
        TimeUp = true;
        foreach (var c in characters)
            if (c.IsAlive) c.Lose();
        Debug.Log("Waktu habis. Seri.");
        GameOver?.Invoke(null);
    }

    public void Register(Character c)
    {
        if (!characters.Contains(c)) characters.Add(c);
    }

    public void NotifyDeath()
    {
        deathThisFrame = true;
    }

    // LateUpdate: semua kematian di frame yang sama tercatat dulu, jadi hasilnya bisa seri.
    void LateUpdate()
    {
        if (!deathThisFrame || IsOver) return;
        deathThisFrame = false;

        var alive = characters.FindAll(c => c.IsAlive);
        if (alive.Count > 1) return;

        IsOver = true;
        Character winner = alive.Count == 1 ? alive[0] : null;
        if (winner != null) winner.Win();

        Debug.Log(winner != null ? "Pertandingan selesai. Pemenang: " + winner.displayName
                                 : "Pertandingan selesai. Seri.");
        GameOver?.Invoke(winner);
    }
}
