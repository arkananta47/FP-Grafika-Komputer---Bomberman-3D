using UnityEngine;

/// <summary>Pemutar musik dan efek suara (singleton, tetap hidup saat pindah scene).</summary>
public class AudioManager : MonoBehaviour
{
    public enum Sfx { BombPlace, Explosion, PowerUp, Death, Click, Win, Lose }

    public static AudioManager Instance { get; private set; }

    [Header("Musik")]
    public AudioClip musicMenu;
    public AudioClip musicGame;
    [Range(0f, 1f)] public float musicVolume = 0.45f;

    [Header("Efek suara")]
    public AudioClip bombPlace;
    public AudioClip explosion;
    public AudioClip powerUp;
    public AudioClip death;
    public AudioClip click;
    public AudioClip jingleWin;
    public AudioClip jingleLose;
    [Range(0f, 1f)] public float sfxVolume = 0.9f;

    AudioSource musicSource;
    AudioSource sfxSource;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.volume = musicVolume;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
    }

    public static void PlayMusic(bool menu)
    {
        if (Instance == null) return;
        var clip = menu ? Instance.musicMenu : Instance.musicGame;
        var src = Instance.musicSource;
        if (src.clip == clip && src.isPlaying) return;
        src.clip = clip;
        src.Play();
    }

    public static void StopMusic()
    {
        if (Instance != null) Instance.musicSource.Stop();
    }

    public static void Play(Sfx sfx)
    {
        if (Instance == null) return;
        AudioClip clip = sfx switch
        {
            Sfx.BombPlace => Instance.bombPlace,
            Sfx.Explosion => Instance.explosion,
            Sfx.PowerUp => Instance.powerUp,
            Sfx.Death => Instance.death,
            Sfx.Click => Instance.click,
            Sfx.Win => Instance.jingleWin,
            _ => Instance.jingleLose,
        };
        if (clip != null) Instance.sfxSource.PlayOneShot(clip, Instance.sfxVolume);
    }
}
