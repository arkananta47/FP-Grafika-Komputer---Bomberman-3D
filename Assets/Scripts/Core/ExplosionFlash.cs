using UnityEngine;

/// <summary>Kilat cahaya ledakan yang meredup lalu dihapus.</summary>
[RequireComponent(typeof(Light))]
public class ExplosionFlash : MonoBehaviour
{
    public float peakIntensity = 8f;
    public float duration = 0.4f;

    Light flash;
    float timer;

    void Awake()
    {
        flash = GetComponent<Light>();
        flash.intensity = peakIntensity;
    }

    void Update()
    {
        timer += Time.deltaTime;
        float t = timer / duration;
        flash.intensity = peakIntensity * (1f - t) * (1f - t);

        if (t >= 1f) Destroy(gameObject);
    }
}
