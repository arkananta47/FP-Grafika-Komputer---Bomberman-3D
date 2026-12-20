using UnityEngine;

/// <summary>Power-up berputar sambil naik-turun mengikuti gelombang sinus.</summary>
public class PowerUpSpin : MonoBehaviour
{
    public float spinSpeed = 90f; // derajat per detik
    public float bobHeight = 0.15f;
    public float bobSpeed = 2f; // gelombang per detik

    Vector3 startPosition;

    void Start()
    {
        startPosition = transform.position;
    }

    void Update()
    {
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

        float offset = Mathf.Sin(Time.time * bobSpeed * 2f * Mathf.PI) * bobHeight;
        transform.position = startPosition + Vector3.up * offset;
    }
}
