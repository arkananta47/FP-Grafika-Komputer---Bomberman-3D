using UnityEngine;

/// <summary>
/// Getaran kamera ringan berbasis "trauma" (0..1) dengan noise Perlin.
/// Tidak menggerakkan transform sendiri: CameraFit menambahkan <see cref="Offset"/> ke posisi hasil fit,
/// sehingga keduanya tidak saling menimpa. Hanya aktif di Play mode.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraShake : MonoBehaviour
{
    [Tooltip("Geser maksimum kamera saat trauma = 1 (unit dunia, di bidang layar).")]
    [Min(0f)] public float maxOffset = 0.18f;
    [Tooltip("Lama getaran dari trauma 1 sampai berhenti (detik).")]
    [Min(0.01f)] public float duration = 0.35f;
    [Tooltip("Kecepatan getaran (Hz kira-kira).")]
    [Min(0f)] public float frequency = 22f;

    float trauma;
    float seed;

    /// <summary>Geser kamera saat ini: x = kanan layar, y = atas layar.</summary>
    public Vector2 Offset { get; private set; }

    void Awake() => seed = Random.value * 100f;

    /// <summary>Tambah getaran (0..1). Beberapa ledakan berdekatan menumpuk, dibatasi 1.</summary>
    public void AddShake(float amount) => trauma = Mathf.Clamp01(trauma + amount);

    void Update()
    {
        if (trauma <= 0f) { Offset = Vector2.zero; return; }
        trauma = Mathf.Max(0f, trauma - Time.deltaTime / duration);
        float strength = trauma * trauma * maxOffset; // kuadrat: getaran kecil terasa halus
        float t = Time.time * frequency;
        Offset = new Vector2(Mathf.PerlinNoise(seed, t) * 2f - 1f,
                             Mathf.PerlinNoise(seed + 37.1f, t) * 2f - 1f) * strength;
    }

    void OnDisable()
    {
        trauma = 0f;
        Offset = Vector2.zero;
    }
}
