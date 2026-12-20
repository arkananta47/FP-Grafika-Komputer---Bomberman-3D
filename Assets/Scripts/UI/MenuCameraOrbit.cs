using UnityEngine;

/// <summary>Kamera menu utama yang berputar mengelilingi arena.</summary>
public class MenuCameraOrbit : MonoBehaviour
{
    public Vector3 center = new Vector3(7f, 0f, 6f);
    public float radius = 14f;
    public float height = 10f;
    public float degreesPerSecond = 6f;

    float angle = -90f;

    void Update()
    {
        angle += degreesPerSecond * Time.deltaTime;
        float rad = angle * Mathf.Deg2Rad;
        transform.position = center + new Vector3(Mathf.Cos(rad) * radius, height, Mathf.Sin(rad) * radius);
        transform.LookAt(center);
    }
}
