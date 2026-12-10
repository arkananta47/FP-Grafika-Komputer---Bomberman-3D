using UnityEngine;

/// <summary>
/// Daftar klip suara game. Satu aset di Resources/AudioLibrary dimuat otomatis oleh AudioManager.
/// </summary>
[CreateAssetMenu(menuName = "Bomberman/Audio Library", fileName = "AudioLibrary")]
public class AudioLibrary : ScriptableObject
{
    [Header("Musik (loop)")]
    public AudioClip menuMusic;
    public AudioClip gameMusic;

    [Header("UI")]
    public AudioClip click;

    [Header("Gameplay")]
    public AudioClip bombPlace;
    public AudioClip explosion;
    public AudioClip powerUp;
    public AudioClip death;

    [Header("Akhir ronde")]
    public AudioClip win;
    public AudioClip lose;
}
