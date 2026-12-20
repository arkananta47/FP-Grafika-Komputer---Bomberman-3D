using UnityEngine;

/// <summary>Denyut skala bom yang makin cepat menjelang meledak.</summary>
[RequireComponent(typeof(Bomb))]
public class BombPulse : MonoBehaviour
{
    public float pulseAmount = 0.12f;
    public float startFrequency = 2f; // denyut per detik
    public float endFrequency = 10f; // denyut per detik

    Bomb bomb;
    Vector3 baseScale;
    float phase;

    void Awake()
    {
        bomb = GetComponent<Bomb>();
        baseScale = transform.localScale;
    }

    void Update()
    {
        float frequency = Mathf.Lerp(startFrequency, endFrequency, bomb.Progress);
        phase += frequency * 2f * Mathf.PI * Time.deltaTime;

        float factor = 1f + Mathf.Sin(phase) * pulseAmount;
        transform.localScale = baseScale * factor;
    }
}
