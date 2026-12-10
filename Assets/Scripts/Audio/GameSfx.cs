using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Efek suara gameplay. Hanya mendengarkan event yang sudah ada (bom ditaruh, bom meledak, power-up diambil,
/// karakter mati) lalu memutar klip dari AudioLibrary; tidak mengubah logika game.
/// </summary>
public class GameSfx : MonoBehaviour
{
    [Tooltip("Ledakan yang terjadi dalam selang ini (detik) hanya bersuara sekali, supaya ledakan berantai tidak terlalu keras.")]
    [Min(0f)] public float explosionCooldown = 0.08f;

    readonly List<PowerUpReceiver> receivers = new List<PowerUpReceiver>();
    readonly List<CharacterHealth> characters = new List<CharacterHealth>();
    float lastExplosion = -1f;

    static AudioLibrary Lib => AudioManager.Library;

    void OnEnable()
    {
        BombPlacer.AnyBombPlaced += OnBombPlaced;
        Bomb.Exploded += OnExploded;
    }

    void Start()
    {
        receivers.AddRange(FindObjectsByType<PowerUpReceiver>());
        foreach (var r in receivers) r.PickedUp += OnPickedUp;
        characters.AddRange(CharacterHealth.All);
        foreach (var c in characters) c.Died += OnDied;
    }

    void OnDisable()
    {
        BombPlacer.AnyBombPlaced -= OnBombPlaced;
        Bomb.Exploded -= OnExploded;
        foreach (var r in receivers) if (r != null) r.PickedUp -= OnPickedUp;
        foreach (var c in characters) if (c != null) c.Died -= OnDied;
        receivers.Clear();
        characters.Clear();
    }

    void OnBombPlaced(BombPlacer placer, Bomb bomb) => AudioManager.PlaySfx(Lib != null ? Lib.bombPlace : null, 0.9f);

    void OnExploded(Bomb bomb, ArenaGenerator arena, IReadOnlyList<Bomb.BlastCell> cells)
    {
        if (Time.time - lastExplosion < explosionCooldown) return;
        lastExplosion = Time.time;
        AudioManager.PlaySfx(Lib != null ? Lib.explosion : null, 1f, 0.08f);
    }

    void OnPickedUp(PowerUpType type) => AudioManager.PlaySfx(Lib != null ? Lib.powerUp : null, 0.8f, 0.02f);

    void OnDied(CharacterHealth who) => AudioManager.PlaySfx(Lib != null ? Lib.death : null, 0.9f, 0f);
}
