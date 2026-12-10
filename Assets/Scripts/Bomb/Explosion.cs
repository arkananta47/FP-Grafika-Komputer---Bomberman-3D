using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Api ledakan di satu petak. Selama hidup, membunuh karakter yang berada di petak ini
/// dan langsung meledakkan bom yang ditaruh di petak ini.
/// </summary>
public class Explosion : MonoBehaviour
{
    static readonly List<Explosion> Active = new List<Explosion>();
    /// <summary>Semua api yang sedang menyala (dipakai AI). Jangan diubah.</summary>
    public static IReadOnlyList<Explosion> All => Active;

    [Tooltip("Bagian awal durasi untuk membesar (0..1).")]
    [Range(0.01f, 0.5f)] public float growPortion = 0.15f;
    [Tooltip("Bagian akhir durasi untuk mengecil (0..1).")]
    [Range(0.01f, 0.5f)] public float shrinkPortion = 0.35f;

    ArenaGenerator arena;
    Vector2Int cell;
    Vector3 baseScale;
    float duration = 0.6f, age;

    public Vector2Int Cell => cell;
    /// <summary>Sisa waktu api masih berbahaya (detik).</summary>
    public float TimeLeft => Mathf.Max(0f, duration - age);

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    void Awake()
    {
        baseScale = transform.localScale;
        transform.localScale = Vector3.zero;
    }

    public void Init(ArenaGenerator arena, Vector2Int cell, float duration)
    {
        this.arena = arena;
        this.cell = cell;
        this.duration = duration;
        Damage(); // langsung kena di frame yang sama dengan ledakan
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = age / duration;
        float s = t < growPortion ? t / growPortion
                : t > 1f - shrinkPortion ? Mathf.Clamp01((1f - t) / shrinkPortion)
                : 1f;
        transform.localScale = baseScale * s;

        if (age >= duration) { Destroy(gameObject); return; }
        Damage();
    }

    void Damage()
    {
        if (arena == null) return;
        for (int i = CharacterHealth.All.Count - 1; i >= 0; i--)
        {
            var h = CharacterHealth.All[i];
            if (h != null && h.IsAlive && h.CurrentCell == cell) h.Kill();
        }
        var bomb = Bomb.FindAt(cell);
        if (bomb != null) bomb.TriggerChain(0f);
        var powerUp = PowerUp.FindAt(cell);
        if (powerUp != null) powerUp.DestroyByExplosion();
    }
}
