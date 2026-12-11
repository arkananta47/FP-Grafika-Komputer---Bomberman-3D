using UnityEngine;

/// <summary>
/// Menyimpan pilihan durasi pertandingan yang dipilih sebelum masuk ke game (2, 3, atau 5 menit)
/// beserta aturan ambang waktu speed boost-nya.
/// </summary>
public static class MatchConfig
{
    public const int DefaultMinutes = 3;

    public static int SelectedMinutes { get; private set; } = DefaultMinutes;
    public static bool HasSelection { get; private set; }
    public static float DurationSeconds => SelectedMinutes * 60f;

    public static void SetMinutes(int minutes)
    {
        SelectedMinutes = Mathf.Max(1, minutes);
        HasSelection = true;
    }

    /// <summary>
    /// Sisa waktu (detik) saat semua pemain mendapat speed boost:
    /// 2 menit & 3 menit → saat sisa 1 menit (60s); 5 menit → saat sisa 2 menit (120s).
    /// </summary>
    public static float GetSpeedBoostThresholdSeconds(float roundDurationSeconds)
    {
        if (roundDurationSeconds >= 299f) return 120f;
        if (roundDurationSeconds > 60f) return 60f;
        return roundDurationSeconds * 0.5f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        SelectedMinutes = DefaultMinutes;
        HasSelection = false;
    }
}
