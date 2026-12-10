using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Membingkai arena sebesar mungkin di layar dengan kamera perspective yang miring (pitch), tanpa yaw/roll.
///
/// Cara kerja: kotak arena (lebar x panjang grid, dari dasar lantai sampai tinggi tembok/karakter) punya 8 titik sudut.
/// Dengan rotasi kamera tetap, posisi kamera = pusatArena + a*right + b*up - d*forward. Untuk tiap titik,
/// syarat "masuk layar dengan margin" adalah |x| <= k*z (horizontal & vertikal), linear terhadap a, b, d.
/// Jarak d terkecil yang memenuhi semua titik dihitung langsung, dan a, b dipilih agar sisa ruang kiri = kanan,
/// atas = bawah, sehingga arena tepat di tengah layar.
///
/// Dihitung ulang setiap kali kamera akan dirender, jadi perubahan ukuran arena, aspect ratio, atau nilai
/// di Inspector langsung terlihat, termasuk di Edit mode.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class CameraFit : MonoBehaviour
{
    [Tooltip("Arena yang dibingkai. Kosong = dicari otomatis.")]
    public ArenaGenerator arena;

    [Tooltip("Sudut miring kamera ke bawah (derajat). 90 = tegak lurus dari atas.")]
    [Range(10f, 89f)] public float pitch = 55f;
    [Tooltip("Field of view vertikal (derajat).")]
    [Range(5f, 120f)] public float fieldOfView = 30f;
    [Tooltip("Jarak minimum isi arena ke tepi layar, sebagai bagian dari lebar/tinggi layar (0.02 = 2%).")]
    [Range(0f, 0.2f)] public float margin = 0.02f;
    [Tooltip("Tinggi karakter tertinggi di atas lantai (unit). Tinggi kotak = max(tinggi tembok 1 petak, nilai ini).")]
    [Min(0f)] public float characterHeight = 0.9f;
    [Tooltip("Bagian atas layar yang dikosongkan untuk HUD (0.12 = 12% tinggi layar). Arena dipusatkan di sisa layar.")]
    [Range(0f, 0.4f)] public float topInset = 0f;

    Camera cam;

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        Fit();
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
    }

    void OnValidate()
    {
        if (isActiveAndEnabled) Fit();
    }

    void LateUpdate() => Fit();

    // Dipanggil tepat sebelum kamera ini dirender: menangkap perubahan aspect (resize Game view) di Edit mode.
    void OnBeginCameraRendering(ScriptableRenderContext context, Camera renderingCamera)
    {
        if (renderingCamera == cam) Fit();
    }

    [ContextMenu("Fit Now")]
    public void Fit()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (arena == null) arena = FindAnyObjectByType<ArenaGenerator>();
        if (cam == null || arena == null) return;

        float aspect = cam.aspect;
        if (aspect <= 0f || float.IsNaN(aspect)) return;

        int w = arena.HasGrid ? arena.Width : arena.width;
        int h = arena.HasGrid ? arena.Height : arena.height;
        float cell = arena.CellSize;
        Vector3 center = arena.transform.position;

        float halfX = w * cell * 0.5f;
        float halfZ = h * cell * 0.5f;
        float yMin = -arena.floorThickness;
        float yMax = Mathf.Max(cell, characterHeight);

        Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
        Vector3 right = rot * Vector3.right;
        Vector3 up = rot * Vector3.up;
        Vector3 forward = rot * Vector3.forward;

        // Batas layar dalam NDC (-1..1): kiri/kanan & bawah = margin; atas = margin + topInset (ruang HUD).
        float scale = Mathf.Max(0.01f, 1f - 2f * margin);
        float topScale = Mathf.Max(0.01f, 1f - 2f * (margin + topInset));
        float tanV = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        float kTop = tanV * topScale;
        float kBottom = tanV * scale;
        float kH = tanV * aspect * scale;

        // Untuk setiap sudut (relatif pusat arena): x, y, z di sumbu kamera.
        float maxA = float.MinValue, maxB = float.MinValue, maxC = float.MinValue, maxD = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var p = new Vector3((i & 1) == 0 ? -halfX : halfX,
                                (i & 2) == 0 ? yMin : yMax,
                                (i & 4) == 0 ? -halfZ : halfZ);
            float x = Vector3.Dot(p, right);
            float y = Vector3.Dot(p, up);
            float z = Vector3.Dot(p, forward);
            maxA = Mathf.Max(maxA, x - kH * z);   // tepi kanan
            maxB = Mathf.Max(maxB, -x - kH * z);  // tepi kiri
            maxC = Mathf.Max(maxC, y - kTop * z);     // tepi atas
            maxD = Mathf.Max(maxD, -y - kBottom * z); // tepi bawah
        }

        float distance = Mathf.Max((maxA + maxB) / (2f * kH), (maxC + maxD) / (kTop + kBottom));

        // Geser kamera agar sisa ruang di dalam batas sama di kedua sisi (dihitung di koordinat layar, bukan linear,
        // karena titik terjauh kiri/kanan atau atas/bawah bisa berada di kedalaman berbeda).
        float offsetRight = CenterOffset(halfX, yMin, yMax, halfZ, right, forward, distance, kH, kH);
        float offsetUp = CenterOffset(halfX, yMin, yMax, halfZ, up, forward, distance, kTop, kBottom);
        Vector3 position = center + right * offsetRight + up * offsetUp - forward * distance;

        // Getaran kamera (CameraShake) ditambahkan di sini, di atas hasil fit, supaya tidak saling menimpa.
        if (Application.isPlaying && TryGetComponent(out CameraShake shake))
            position += right * shake.Offset.x + up * shake.Offset.y;

        // Terapkan hanya jika berubah, supaya scene tidak terus ditandai berubah di Edit mode.
        bool changed = cam.orthographic
                       || Mathf.Abs(cam.fieldOfView - fieldOfView) > 1e-4f
                       || (transform.position - position).sqrMagnitude > 1e-8f
                       || Quaternion.Angle(transform.rotation, rot) > 1e-3f;
        if (!changed) return;

        cam.orthographic = false;
        cam.fieldOfView = fieldOfView;
        transform.SetPositionAndRotation(position, rot);
    }

    /// <summary>
    /// Offset s di sepanjang sumbu layar <paramref name="axis"/> sehingga sisa ruang ke batas positif
    /// (<paramref name="limitPos"/>) sama dengan sisa ruang ke batas negatif (<paramref name="limitNeg"/>).
    /// Batas dalam satuan tan (x/z). Selisihnya turun monoton terhadap s → bisection.
    /// </summary>
    static float CenterOffset(float halfX, float yMin, float yMax, float halfZ, Vector3 axis, Vector3 forward, float distance,
                              float limitPos, float limitNeg)
    {
        var u = new float[8];
        var depth = new float[8];
        float lo = float.MaxValue, hi = float.MinValue;
        float maxDepth = 0f;
        for (int i = 0; i < 8; i++)
        {
            var p = new Vector3((i & 1) == 0 ? -halfX : halfX,
                                (i & 2) == 0 ? yMin : yMax,
                                (i & 4) == 0 ? -halfZ : halfZ);
            u[i] = Vector3.Dot(p, axis);
            depth[i] = Mathf.Max(1e-4f, Vector3.Dot(p, forward) + distance);
            lo = Mathf.Min(lo, u[i]);
            hi = Mathf.Max(hi, u[i]);
            maxDepth = Mathf.Max(maxDepth, depth[i]);
        }
        // Batas asimetris bisa menggeser pusat di luar rentang titik: perlebar rentang pencarian.
        float pad = (Mathf.Abs(limitPos) + Mathf.Abs(limitNeg)) * maxDepth;
        lo -= pad;
        hi += pad;

        for (int iter = 0; iter < 40; iter++)
        {
            float s = (lo + hi) * 0.5f;
            float pos = float.MinValue, neg = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                float n = (u[i] - s) / depth[i];
                pos = Mathf.Max(pos, n);
                neg = Mathf.Max(neg, -n);
            }
            if (pos - limitPos > neg - limitNeg) lo = s; else hi = s;
        }
        return (lo + hi) * 0.5f;
    }
}
