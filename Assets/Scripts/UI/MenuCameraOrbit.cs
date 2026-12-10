using UnityEngine;

/// <summary>Kamera latar main menu: berputar pelan mengelilingi arena dengan sedikit naik-turun.</summary>
public class MenuCameraOrbit : MonoBehaviour
{
    public Vector3 center = Vector3.zero;
    [Min(1f)] public float distance = 20f;
    [Range(5f, 85f)] public float pitch = 38f;
    [Tooltip("Derajat per detik.")]
    public float speed = 5f;
    [Tooltip("Sudut awal (derajat).")]
    public float startYaw = 20f;
    [Min(0f)] public float pitchWave = 4f;
    [Tooltip("Titik pandang digeser ke bawah layar supaya judul di atas tidak menutupi arena (unit).")]
    public float lookOffsetY = 2f;

    float yaw;

    void OnEnable()
    {
        yaw = startYaw;
        Place();
    }

    void LateUpdate()
    {
        yaw += speed * Time.unscaledDeltaTime;
        Place();
    }

    void Place()
    {
        float p = pitch + Mathf.Sin(Time.unscaledTime * 0.3f) * pitchWave;
        var rot = Quaternion.Euler(p, yaw, 0f);
        var look = center + Vector3.up * lookOffsetY;
        transform.SetPositionAndRotation(look - rot * Vector3.forward * distance, rot);
    }
}
