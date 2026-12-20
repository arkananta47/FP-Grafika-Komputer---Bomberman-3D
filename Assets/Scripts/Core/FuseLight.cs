using UnityEngine;

/// <summary>Cahaya sumbu bom yang berkedip halus memakai Perlin noise.</summary>
[RequireComponent(typeof(Light))]
public class FuseLight : MonoBehaviour
{
    public float baseIntensity = 1.5f;
    public float flicker = 0.6f;
    public float speed = 8f;

    Light fuse;
    float seed; // supaya setiap bom berkedip dengan pola berbeda

    void Awake()
    {
        fuse = GetComponent<Light>();
        seed = Random.value * 100f;
    }

    void Update()
    {
        float noise = Mathf.PerlinNoise(seed, Time.time * speed) - 0.5f;
        fuse.intensity = baseIntensity * (1f + noise * 2f * flicker);
    }
}
