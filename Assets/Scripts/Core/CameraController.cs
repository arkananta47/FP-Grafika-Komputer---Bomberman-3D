using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>Kamera game: mode miring (scroll = zoom) dan mode atas ortografik (tombol C).</summary>
[RequireComponent(typeof(Camera))]
public class CameraController : MonoBehaviour
{
    public ArenaGenerator arena;

    [Header("Mode miring (perspektif)")]
    public float pitch = 65f; // derajat
    [FormerlySerializedAs("minDistance")]
    public float distance = 16f;
    public float maxDistance = 22f;
    public float zoomStep = 1.5f;
    public float focusOffset = -0.75f; // geser fokus supaya peta tampak di tengah layar

    [Header("Mode atas (ortografik)")]
    public float overviewHeight = 30f;

    Camera cam;
    float extraZoom;
    bool overview;

    void Awake()
    {
        cam = GetComponent<Camera>();
    }

    void LateUpdate()
    {
        HandleInput();
        if (overview) UpdateOverview();
        else UpdateTilted();
    }

    void HandleInput()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.cKey.wasPressedThisFrame)
        {
            overview = !overview;
            cam.orthographic = overview;
        }

        var mouse = Mouse.current;
        if (mouse != null && !overview)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                extraZoom -= Mathf.Sign(scroll) * zoomStep;
                extraZoom = Mathf.Clamp(extraZoom, 0f, maxDistance - distance);
            }
        }
    }

    void UpdateTilted()
    {
        float d = distance + extraZoom;

        Vector3 focus = ArenaCenter() + Vector3.forward * focusOffset;

        Quaternion rotation = Quaternion.Euler(pitch, 0f, 0f);
        transform.rotation = rotation;
        transform.position = focus - rotation * Vector3.forward * d;
    }

    void UpdateOverview()
    {
        transform.position = ArenaCenter() + Vector3.up * overviewHeight;
        transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        // orthographicSize = setengah tinggi layar, jadi lebar arena dibagi rasio layar.
        float halfHeight = arena.height / 2f;
        float halfWidth = arena.width / 2f / cam.aspect;
        cam.orthographicSize = Mathf.Max(halfHeight, halfWidth) + 0.5f;
    }

    Vector3 ArenaCenter()
    {
        return new Vector3((arena.width - 1) / 2f, 0f, (arena.height - 1) / 2f);
    }
}
