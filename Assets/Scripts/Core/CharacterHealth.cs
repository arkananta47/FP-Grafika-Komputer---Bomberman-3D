using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Status hidup/mati karakter (player maupun musuh). Ledakan mencari target lewat CharacterHealth.All
/// dan memeriksa petak yang ditempati (petak tempat titik tengah karakter berada).
/// </summary>
[DisallowMultipleComponent]
public class CharacterHealth : MonoBehaviour
{
    public static readonly List<CharacterHealth> All = new List<CharacterHealth>();

    [Tooltip("Kosong = dicari otomatis.")]
    public ArenaGenerator arena;
    [Tooltip("Kosong = dicari otomatis.")]
    public CharacterAnimator characterAnimator;
    [Tooltip("Komponen yang dimatikan saat mati (gerak, input, bom).")]
    public Behaviour[] disableOnDeath;

    public bool IsAlive { get; private set; } = true;
    public Vector2Int CurrentCell => arena != null ? arena.WorldToGrid(transform.position) : Vector2Int.zero;

    /// <summary>Dipanggil sekali saat karakter mati.</summary>
    public event Action<CharacterHealth> Died;

    void Awake()
    {
        if (arena == null) arena = FindAnyObjectByType<ArenaGenerator>();
        if (characterAnimator == null) characterAnimator = GetComponent<CharacterAnimator>();
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void Kill()
    {
        if (!enabled || !IsAlive) return;
        IsAlive = false;
        if (disableOnDeath != null)
            foreach (var b in disableOnDeath)
                if (b != null) b.enabled = false;
        if (TryGetComponent<PlayerInputController>(out var input)) input.enabled = false;
        if (TryGetComponent<EnemyAIController>(out var ai)) ai.enabled = false;
        if (characterAnimator != null) characterAnimator.PlayDeath();
        Died?.Invoke(this);
    }
}
