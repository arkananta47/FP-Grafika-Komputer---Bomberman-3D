using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kemampuan menaruh bom. Generik: dipanggil oleh input pemain atau AI lewat TryPlaceBomb().
/// Nilai di sini (jumlah bom, jangkauan, waktu ledak) adalah yang diubah oleh power-up.
/// </summary>
[DisallowMultipleComponent]
public class BombPlacer : MonoBehaviour
{
    public Bomb bombPrefab;
    [Tooltip("Warna badan bom milik karakter ini (aksen karakter). Alpha 0 = warna asli prefab.")]
    public Color bombColor = new Color(0f, 0f, 0f, 0f);
    [Tooltip("Kosong = dicari otomatis.")]
    public ArenaGenerator arena;

    [Header("Stats")]
    [Tooltip("Jumlah bom aktif maksimum.")]
    [Min(1)] public int maxBombs = 1;
    [Tooltip("Jangkauan ledakan ke tiap arah (petak).")]
    [Min(1)] public int bombRange = 2;
    [Tooltip("Waktu sampai bom meledak (detik).")]
    [Min(0.1f)] public float fuseTime = 3f;

    readonly List<Bomb> activeBombs = new List<Bomb>();

    public int ActiveBombCount => activeBombs.Count;
    /// <summary>Bom yang masih bisa ditaruh sekarang.</summary>
    public int AvailableBombs => Mathf.Max(0, maxBombs - activeBombs.Count);

    /// <summary>
    /// Dipanggil saat jumlah bom aktif, maxBombs, atau bombRange berubah (untuk UI). Hanya pemberitahuan.
    /// </summary>
    public event Action<BombPlacer> StatsChanged;

    /// <summary>Dipanggil setiap kali karakter mana pun berhasil menaruh bom (untuk suara/efek).</summary>
    public static event Action<BombPlacer, Bomb> AnyBombPlaced;

    /// <summary>Panggil setelah mengubah maxBombs / bombRange dari luar (mis. power-up).</summary>
    public void NotifyStatsChanged() => StatsChanged?.Invoke(this);

    void Awake()
    {
        if (arena == null) arena = FindAnyObjectByType<ArenaGenerator>();
    }

    /// <summary>Taruh bom di tengah petak yang sedang ditempati. False jika tidak bisa.</summary>
    public bool TryPlaceBomb()
    {
        if (!isActiveAndEnabled || bombPrefab == null || arena == null) return false;
        activeBombs.RemoveAll(b => b == null);
        if (activeBombs.Count >= maxBombs) return false;

        var cell = arena.WorldToGrid(transform.position);
        if (!arena.IsWalkable(cell) || Bomb.FindAt(cell) != null) return false;

        var bomb = Instantiate(bombPrefab, arena.GridToWorld(cell), Quaternion.identity);
        bomb.name = $"Bomb_{cell.x}_{cell.y}";
        bomb.Init(arena, cell, bombRange, fuseTime, this);
        if (bombColor.a > 0f) bomb.SetBodyColor(bombColor);
        activeBombs.Add(bomb);
        NotifyStatsChanged();
        AnyBombPlaced?.Invoke(this, bomb);
        return true;
    }

    /// <summary>Dipanggil bom saat meledak / dihapus.</summary>
    public void OnBombFinished(Bomb bomb)
    {
        if (activeBombs.Remove(bomb)) NotifyStatsChanged();
    }

    void OnValidate()
    {
        if (Application.isPlaying) NotifyStatsChanged(); // nilai diubah di Inspector saat Play
    }
}
