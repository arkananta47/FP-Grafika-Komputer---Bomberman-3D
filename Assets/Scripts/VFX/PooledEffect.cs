using System;
using UnityEngine;

/// <summary>
/// Efek partikel yang dipakai ulang lewat pool.
/// Particle System anak yang <c>loop</c> = "berkelanjutan": terus memancar selama waktu tahan (hold),
/// yaitu selama api ledakan masih berbahaya. Setelah hold selesai, pancaran dihentikan dan simulasi
/// dipercepat (<c>fadeSpeed</c>) supaya partikel yang tersisa cepat hilang. Sistem non-loop (burst) diputar sekali.
/// Kembali ke pool begitu semua partikel (dan kilatan cahaya) selesai.
/// </summary>
public class PooledEffect : MonoBehaviour
{
    [Tooltip("Batas waktu maksimum setelah hold selesai sebelum paksa dikembalikan ke pool (detik).")]
    [Min(0.1f)] public float maxLifetime = 3f;

    ParticleSystem[] systems;
    float timer, hold, fadeSpeed, limit;
    bool ended;
    Action<PooledEffect> release;

    public ExplosionFlash Flash { get; private set; }

    void Awake()
    {
        systems = GetComponentsInChildren<ParticleSystem>(true);
        Flash = GetComponentInChildren<ExplosionFlash>(true);
    }

    internal void SetRelease(Action<PooledEffect> onRelease) => release = onRelease;

    /// <param name="holdTime">Lama sistem berkelanjutan memancar (detik). 0 = langsung berhenti (hanya burst).</param>
    /// <param name="fadeSpeedAfterHold">Kecepatan simulasi setelah hold (1 = normal, 3 = sisa partikel hilang 3x lebih cepat).</param>
    public void Play(float holdTime, float fadeSpeedAfterHold)
    {
        hold = Mathf.Max(0f, holdTime);
        fadeSpeed = Mathf.Max(0.1f, fadeSpeedAfterHold);
        timer = 0f;
        ended = false;
        limit = hold + maxLifetime;
        foreach (var ps in systems)
        {
            var main = ps.main;
            main.simulationSpeed = 1f;
            ps.Clear(false);
            ps.Play(false);
        }
        if (hold <= 0f) EndHold();
    }

    void EndHold()
    {
        ended = true;
        foreach (var ps in systems)
        {
            if (ps.main.loop) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            var main = ps.main;
            main.simulationSpeed = fadeSpeed;
        }
    }

    void Update()
    {
        timer += Time.deltaTime;
        if (!ended && timer >= hold) EndHold();
        if (timer >= limit || (ended && timer > 0.05f && !IsBusy())) release?.Invoke(this);
    }

    bool IsBusy()
    {
        if (Flash != null && Flash.IsActive) return true;
        foreach (var ps in systems)
            if (ps.IsAlive(false)) return true;
        return false;
    }
}
