using UnityEngine;

/// <summary>Mode permainan: solo melawan AI atau multiplayer lokal di 1 perangkat.</summary>
public enum GameMode
{
    SinglePlayer = 0,
    LocalMultiplayer = 1,
}

/// <summary>Tingkat kesulitan lawan AI.</summary>
public enum AIDifficulty
{
    Easy = 0,
    Medium = 1,
    Hard = 2,
}

/// <summary>
/// Menyimpan pilihan mode permainan (1P vs AI / 2P lokal), durasi pertandingan (2, 3, atau 5 menit),
/// dan tingkat kesulitan AI (Easy, Medium, Hard) yang dipilih sebelum masuk ke game,
/// beserta aturan ambang waktu speed boost-nya.
/// </summary>
public static class MatchConfig
{
    public const GameMode DefaultMode = GameMode.SinglePlayer;
    public const int DefaultMinutes = 3;
    public const AIDifficulty DefaultDifficulty = AIDifficulty.Medium;

    public static GameMode SelectedMode { get; private set; } = DefaultMode;
    public static bool HasModeSelection { get; private set; }
    public static bool IsMultiplayer => SelectedMode == GameMode.LocalMultiplayer;

    public static int SelectedMinutes { get; private set; } = DefaultMinutes;
    public static bool HasSelection { get; private set; }
    public static float DurationSeconds => SelectedMinutes * 60f;

    public static AIDifficulty SelectedDifficulty { get; private set; } = DefaultDifficulty;
    public static bool HasDifficultySelection { get; private set; }

    public static void SetMode(GameMode mode)
    {
        SelectedMode = mode;
        HasModeSelection = true;
    }

    public static void SetMinutes(int minutes)
    {
        SelectedMinutes = Mathf.Max(1, minutes);
        HasSelection = true;
    }

    public static void SetDifficulty(AIDifficulty difficulty)
    {
        SelectedDifficulty = difficulty;
        HasDifficultySelection = true;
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
        SelectedMode = DefaultMode;
        HasModeSelection = false;
        SelectedMinutes = DefaultMinutes;
        HasSelection = false;
        SelectedDifficulty = DefaultDifficulty;
        HasDifficultySelection = false;
    }
}
