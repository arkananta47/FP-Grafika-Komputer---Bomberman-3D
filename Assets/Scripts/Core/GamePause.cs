using UnityEngine;

/// <summary>Status jeda global. Saat dijeda, Time.timeScale = 0 dan input/AI gameplay diabaikan.</summary>
public static class GamePause
{
    public static bool IsPaused { get; private set; }

    public static void Set(bool paused)
    {
        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
    }

    // Jangan sampai jeda terbawa ke sesi Play berikutnya (Enter Play Mode tanpa domain reload).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState() => Set(false);
}
