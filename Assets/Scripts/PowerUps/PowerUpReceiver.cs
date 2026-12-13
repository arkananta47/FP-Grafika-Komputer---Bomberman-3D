using System;
using UnityEngine;

/// <summary>
/// Menerapkan efek power-up ke karakter ini. Karakter tanpa komponen ini tidak bisa mengambil power-up.
/// </summary>
[DisallowMultipleComponent]
public class PowerUpReceiver : MonoBehaviour
{
    [Tooltip("Kosong = dicari otomatis.")]
    public BombPlacer bombPlacer;
    [Tooltip("Kosong = dicari otomatis.")]
    public GridMover mover;
    [Tooltip("Kosong = dicari / ditambahkan otomatis.")]
    public PowerUpAbsorbEffect absorbEffect;

    [Header("Extra Bomb")]
    [Min(1)] public int bombsPerPickup = 1;
    [Tooltip("Batas jumlah bom aktif maksimum.")]
    [Min(1)] public int maxBombsLimit = 8;

    [Header("Blast Range")]
    [Min(1)] public int rangePerPickup = 1;
    [Tooltip("Batas jangkauan ledakan.")]
    [Min(1)] public int maxRangeLimit = 8;

    [Header("Speed Boost")]
    [Tooltip("Pengali kecepatan selama efek aktif (> 1 memakai animasi Running Fast).")]
    [Min(1.01f)] public float speedMultiplier = 1.6f;
    [Tooltip("Lama efek kecepatan (detik). Mengambil lagi mengulang timer.")]
    [Min(0.1f)] public float speedBoostDuration = 10f;

    float baseSpeedMultiplier = 1f;
    float speedTimer;
    bool permanentSpeedBoost;

    public float SpeedBoostRemaining => speedTimer;
    public float SpeedBoostDuration => speedBoostDuration;
    public bool HasPermanentSpeedBoost => permanentSpeedBoost;
    public bool SpeedBoostActive => speedTimer > 0f || permanentSpeedBoost;
    public event Action<PowerUpType> PickedUp;
    /// <summary>true saat speed boost mulai / diulang, false saat habis. Hanya pemberitahuan (untuk UI).</summary>
    public event Action<bool> SpeedBoostChanged;

    void Awake()
    {
        if (bombPlacer == null) bombPlacer = GetComponent<BombPlacer>();
        if (mover == null) mover = GetComponent<GridMover>();
        if (absorbEffect == null) absorbEffect = GetComponent<PowerUpAbsorbEffect>();
        if (absorbEffect == null) absorbEffect = gameObject.AddComponent<PowerUpAbsorbEffect>();
        if (mover != null) baseSpeedMultiplier = mover.speedMultiplier;
    }

    /// <summary>Aktifkan speed boost permanen hingga akhir ronde (dipicu oleh timer).</summary>
    public void GrantPermanentSpeedBoost()
    {
        if (permanentSpeedBoost) return;
        permanentSpeedBoost = true;
        baseSpeedMultiplier = Mathf.Max(baseSpeedMultiplier, speedMultiplier);
        if (mover != null) mover.speedMultiplier = Mathf.Max(mover.speedMultiplier, baseSpeedMultiplier);
        SpeedBoostChanged?.Invoke(true);
    }

    public void Apply(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.ExtraBomb:
                if (bombPlacer != null)
                {
                    bombPlacer.maxBombs = Mathf.Min(bombPlacer.maxBombs + bombsPerPickup, maxBombsLimit);
                    bombPlacer.NotifyStatsChanged();
                }
                break;
            case PowerUpType.BlastRange:
                if (bombPlacer != null)
                {
                    bombPlacer.bombRange = Mathf.Min(bombPlacer.bombRange + rangePerPickup, maxRangeLimit);
                    bombPlacer.NotifyStatsChanged();
                }
                break;
            case PowerUpType.SpeedBoost:
                speedTimer = speedBoostDuration;
                if (mover != null) mover.speedMultiplier = speedMultiplier;
                SpeedBoostChanged?.Invoke(true);
                break;
        }
        if (absorbEffect == null) absorbEffect = GetComponent<PowerUpAbsorbEffect>() ?? gameObject.AddComponent<PowerUpAbsorbEffect>();
        absorbEffect.Play(type);
        PickedUp?.Invoke(type);
    }

    void Update()
    {
        if (speedTimer <= 0f) return;
        speedTimer -= Time.deltaTime;
        if (speedTimer <= 0f)
        {
            speedTimer = 0f;
            if (mover != null) mover.speedMultiplier = baseSpeedMultiplier;
            SpeedBoostChanged?.Invoke(false);
        }
    }
}
