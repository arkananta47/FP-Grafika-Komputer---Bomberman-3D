using UnityEngine;

/// <summary>Point light sesaat: menyala penuh lalu meredup (kuadratik) dalam durasi tertentu.</summary>
[RequireComponent(typeof(Light))]
public class ExplosionFlash : MonoBehaviour
{
    Light lightSource;
    float peak, duration, age;

    public bool IsActive { get; private set; }

    void Awake()
    {
        lightSource = GetComponent<Light>();
        lightSource.enabled = false;
    }

    public void Play(Color color, float intensity, float range, float lightDuration)
    {
        if (lightSource == null) lightSource = GetComponent<Light>();
        peak = intensity;
        duration = Mathf.Max(0.01f, lightDuration);
        age = 0f;
        IsActive = intensity > 0f;
        lightSource.color = color;
        lightSource.range = range;
        lightSource.intensity = peak;
        lightSource.enabled = IsActive;
    }

    void Update()
    {
        if (!IsActive) return;
        age += Time.deltaTime;
        float t = age / duration;
        if (t >= 1f) { Stop(); return; }
        float k = 1f - t;
        lightSource.intensity = peak * k * k;
    }

    void OnDisable() => Stop();

    void Stop()
    {
        IsActive = false;
        if (lightSource != null) lightSource.enabled = false;
    }
}
