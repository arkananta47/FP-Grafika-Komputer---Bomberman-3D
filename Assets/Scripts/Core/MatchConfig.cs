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
/// Menyimpan pilihan mode permainan (1P vs AI / 2P lokal), jumlah pemain (2–4), pilihan map,
/// durasi pertandingan (2, 3, atau 5 menit), dan tingkat kesulitan AI (Easy, Medium, Hard)
/// yang dipilih sebelum masuk ke game, beserta aturan validasi map & ambang waktu speed boost-nya.
/// </summary>
public static class MatchConfig
{
    public const GameMode DefaultMode = GameMode.SinglePlayer;
    public const int DefaultPlayerCount = 2;
    public const int MinPlayerCount = 2;
    public const int MaxPlayerCount = 4;
    public const MapId DefaultMap = MapId.ClassicIsland;
    public const int DefaultMinutes = 3;
    public const AIDifficulty DefaultDifficulty = AIDifficulty.Medium;

    public static GameMode SelectedMode { get; private set; } = DefaultMode;
    public static bool HasModeSelection { get; private set; }
    public static bool IsMultiplayer => SelectedMode == GameMode.LocalMultiplayer;

    public static int SelectedPlayerCount { get; private set; } = DefaultPlayerCount;
    public static bool HasPlayerCountSelection { get; private set; }

    public static MapId SelectedMap { get; private set; } = DefaultMap;
    public static bool HasMapSelection { get; private set; }
    public static MapDefinition SelectedMapDefinition => MapCatalog.Get(SelectedMap);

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

    public static bool IsMapCompatible(MapId mapId, int playerCount) =>
        MapCatalog.Get(mapId).SupportsPlayerCount(playerCount);

    /// <summary>
    /// Mengubah jumlah pemain jika kompatibel dengan map yang sedang aktif.
    /// Mengembalikan false bila map aktif tidak mendukung jumlah pemain tersebut (mis. Map 2 dengan 3/4 pemain).
    /// </summary>
    public static bool TrySetPlayerCount(int count)
    {
        int clamped = Mathf.Clamp(count, MinPlayerCount, MaxPlayerCount);
        if (!IsMapCompatible(SelectedMap, clamped)) return false;
        SelectedPlayerCount = clamped;
        HasPlayerCountSelection = true;
        return true;
    }

    /// <summary>Mengubah jumlah pemain; jika map aktif tidak mendukung, kembali ke DefaultMap.</summary>
    public static void SetPlayerCount(int count)
    {
        int clamped = Mathf.Clamp(count, MinPlayerCount, MaxPlayerCount);
        SelectedPlayerCount = clamped;
        HasPlayerCountSelection = true;
        if (!IsMapCompatible(SelectedMap, clamped))
        {
            SelectedMap = DefaultMap;
            HasMapSelection = true;
        }
    }

    /// <summary>Memilih map hanya jika mendukung jumlah pemain yang sedang dipilih.</summary>
    public static bool TrySetMap(MapId mapId)
    {
        if (!IsMapCompatible(mapId, SelectedPlayerCount)) return false;
        SelectedMap = mapId;
        HasMapSelection = true;
        return true;
    }

    /// <summary>Memilih map dan memastikan jumlah pemain tetap berada dalam kapasitas map tersebut.</summary>
    public static void SetMap(MapId mapId)
    {
        var map = MapCatalog.Get(mapId);
        SelectedMap = map.Id;
        HasMapSelection = true;
        SelectedPlayerCount = Mathf.Clamp(SelectedPlayerCount, map.MinPlayers, map.MaxPlayers);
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
        SelectedPlayerCount = DefaultPlayerCount;
        HasPlayerCountSelection = false;
        SelectedMap = DefaultMap;
        HasMapSelection = false;
        SelectedMinutes = DefaultMinutes;
        HasSelection = false;
        SelectedDifficulty = DefaultDifficulty;
        HasDifficultySelection = false;
    }
}
