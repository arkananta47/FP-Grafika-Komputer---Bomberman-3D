using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pemutar musik & efek suara global (satu instance, bertahan antar scene). Dibuat otomatis saat pertama dipakai.
/// Musik dipilih per scene: scene bernama <see cref="MenuSceneName"/> memutar menuMusic, lainnya gameMusic.
/// Volume = GameAudio.Master × GameAudio.Music / GameAudio.Sfx, diperbarui langsung saat pengaturan berubah.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public const string MenuSceneName = "MainMenu";

    static AudioManager instance;
    AudioLibrary library;
    AudioSource music, sfx, jingle;
    float musicDuck = 1f;
    float pauseDuck = 1f;

    public static AudioLibrary Library => Instance.library;

    public static AudioManager Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("AudioManager");
                instance = go.AddComponent<AudioManager>();
            }
            return instance;
        }
    }

    // Pastikan musik mulai di scene pertama walau belum ada yang memanggil AudioManager.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap() => _ = Instance;

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);

        library = Resources.Load<AudioLibrary>("AudioLibrary");
        music = NewSource(loop: true);
        sfx = NewSource(loop: false);
        jingle = NewSource(loop: false);

        GameAudio.Changed += ApplyVolumes;
        SceneManager.sceneLoaded += OnSceneLoaded;
        ApplyVolumes();
        PlayMusicFor(SceneManager.GetActiveScene());
    }

    void OnDestroy()
    {
        if (instance != this) return;
        GameAudio.Changed -= ApplyVolumes;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    AudioSource NewSource(bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f;
        return s;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        jingle.Stop();
        musicDuck = 1f;
        pauseDuck = 1f;
        ApplyVolumes();
        PlayMusicFor(scene);
    }

    void PlayMusicFor(Scene scene)
    {
        if (library == null) return;
        var clip = scene.name == MenuSceneName ? library.menuMusic : library.gameMusic;
        if (clip == null || (music.clip == clip && music.isPlaying)) return;
        music.clip = clip;
        music.Play();
    }

    void ApplyVolumes()
    {
        music.volume = GameAudio.Master * GameAudio.Music * musicDuck * pauseDuck;
        sfx.volume = GameAudio.Master * GameAudio.Sfx;
        jingle.volume = GameAudio.Master * GameAudio.Sfx;
    }

    /// <summary>Putar efek suara sekali. Pitch sedikit diacak supaya suara berulang tidak monoton.</summary>
    public static void PlaySfx(AudioClip clip, float volume = 1f, float pitchJitter = 0.05f)
    {
        if (clip == null) return;
        var m = Instance;
        m.sfx.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        m.sfx.PlayOneShot(clip, volume);
    }

    /// <summary>Jingle akhir ronde: musik dipelankan dulu supaya jingle terdengar jelas.</summary>
    public static void PlayJingle(AudioClip clip)
    {
        if (clip == null) return;
        var m = Instance;
        m.StopAllCoroutines();
        m.StartCoroutine(m.DuckMusic(0.15f, 0.4f));
        m.jingle.clip = clip;
        m.jingle.Play();
    }

    IEnumerator DuckMusic(float target, float time)
    {
        float start = musicDuck;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            musicDuck = Mathf.Lerp(start, target, t / time);
            ApplyVolumes();
            yield return null;
        }
        musicDuck = target;
        ApplyVolumes();
    }

    /// <summary>Pelankan musik (mis. saat dijeda). 1 = normal.</summary>
    public static void SetMusicDuck(float amount)
    {
        if (instance == null) return;
        instance.pauseDuck = Mathf.Clamp01(amount);
        instance.ApplyVolumes();
    }

    public static void Click() => PlaySfx(Library != null ? Library.click : null, 0.8f, 0.03f);
}
