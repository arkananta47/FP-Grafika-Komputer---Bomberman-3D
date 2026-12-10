using System;
using UnityEngine;

/// <summary>
/// Pengaturan volume (0..1) yang disimpan di PlayerPrefs: Master, Music, SFX.
/// AudioManager membaca nilai ini; menu Settings mengubahnya.
/// </summary>
public static class GameAudio
{
    const string MasterKey = "audio.master";
    const string MusicKey = "audio.music";
    const string SfxKey = "audio.sfx";

    /// <summary>Dipanggil setiap kali salah satu volume berubah.</summary>
    public static event Action Changed;

    public static float Master
    {
        get => PlayerPrefs.GetFloat(MasterKey, 0.8f);
        set => Set(MasterKey, value);
    }

    public static float Music
    {
        get => PlayerPrefs.GetFloat(MusicKey, 0.6f);
        set => Set(MusicKey, value);
    }

    public static float Sfx
    {
        get => PlayerPrefs.GetFloat(SfxKey, 0.8f);
        set => Set(SfxKey, value);
    }

    static void Set(string key, float value)
    {
        PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
