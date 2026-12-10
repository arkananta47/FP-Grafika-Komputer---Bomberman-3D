using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Kamera arena, dua mode:
/// - Follow (followPlayer = true): kamera dekat dan mengunci karakter di tengah layar. Opsional: smoothing
///   (followSmoothTime) dan pembatasan ke tepi arena (clampToArena).
/// - Fit (followPlayer = false): membingkai seluruh arena, seperti dijelaskan di bawah.
///
/// Mode Fit: membingkai arena sebesar mungkin di layar dengan kamera perspective yang miring (pitch), tanpa yaw/roll.
///
/// Yang dibingkai adalah bentuk arena yang sebenarnya, berupa dua kotak: area main (dari lantai sampai tinggi
/// karakter) dan badan air di sekelilingnya (rendah, di bawah lantai). Tanpa air: satu kotak grid penuh.
/// Cara kerja: titik-titik sudut kotak tersebut (relatif pusat arena).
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

    [Header("Follow")]
    [Tooltip("Kamera mengikuti karakter. Mati = membingkai seluruh arena.")]
    public bool followPlayer = true;
    [Tooltip("Karakter yang diikuti. Kosong = dicari otomatis (PlayerInputController).")]
    public Transform followTarget;
    [Tooltip("Jarak kamera ke karakter di sepanjang arah pandang (unit). Makin kecil makin dekat.")]
    [Min(1f)] public float followDistance = 11f;
    [Tooltip("Waktu kamera menyusul karakter (detik). 0 = langsung menempel.")]
    [Min(0f)] public float followSmoothTime = 0f;
    [Tooltip("Batasi titik fokus supaya pandangan tidak keluar jauh dari arena.")]
    public bool clampToArena = false;
    [Tooltip("Ruang ekstra di luar tepi arena yang boleh terlihat saat clamp (unit).")]
    [Min(0f)] public float clampPadding = 0.5f;

    Camera cam;
    Vector3 focus;
    Vector3 focusVelocity;
    bool hasFocus;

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

    void LateUpdate()
    {
        // Titik fokus hanya dimajukan di sini (sekali per frame); callback render cuma menerapkan pose.
        if (followPlayer && Application.isPlaying && TryGetFollowGoal(out Vector3 goal))
        {
            if (!hasFocus || followSmoothTime <= 0f) { focus = goal; focusVelocity = Vector3.zero; }
            else focus = Vector3.SmoothDamp(focus, goal, ref focusVelocity, followSmoothTime);
            hasFocus = true;
        }
        Fit();
    }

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

        if (followPlayer)
        {
            // Edit mode / frame pertama: langsung di posisi karakter tanpa smoothing.
            if (!Application.isPlaying || !hasFocus)
            {
                if (!TryGetFollowGoal(out Vector3 goal)) return;
                focus = goal;
                focusVelocity = Vector3.zero;
                hasFocus = Application.isPlaying;
            }
            Quaternion followRot = Quaternion.Euler(pitch, 0f, 0f);
            Apply(focus - followRot * Vector3.forward * followDistance, followRot);
            return;
        }

        Vector3 center = arena.transform.position;
        Vector3[] pts = GetFramePoints();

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

        // Untuk setiap titik (relatif pusat arena): x, y, z di sumbu kamera.
        float maxA = float.MinValue, maxB = float.MinValue, maxC = float.MinValue, maxD = float.MinValue;
        foreach (var p in pts)
        {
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
        float offsetRight = CenterOffset(pts, right, forward, distance, kH, kH);
        float offsetUp = CenterOffset(pts, up, forward, distance, kTop, kBottom);
        Vector3 position = center + right * offsetRight + up * offsetUp - forward * distance;
        Apply(position, rot);
    }

    void Apply(Vector3 position, Quaternion rot)
    {
        Vector3 right = rot * Vector3.right;
        Vector3 up = rot * Vector3.up;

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
    /// Sudut-sudut bentuk arena relatif ke pusatnya: kotak area main (lantai..tinggi karakter) + badan air
    /// (dasar air..permukaan air). Tanpa material air: satu kotak grid penuh dari dasar lantai.
    /// </summary>
    Vector3[] GetFramePoints()
    {
        int w = arena.HasGrid ? arena.Width : arena.width;
        int h = arena.HasGrid ? arena.Height : arena.height;
        float cell = arena.CellSize;
        float yMax = Mathf.Max(cell, characterHeight);

        if (arena.waterMaterial == null)
            return BoxCorners(w * cell * 0.5f, h * cell * 0.5f, -arena.floorThickness, yMax, null);

        var pts = BoxCorners((w - 2) * cell * 0.5f, (h - 2) * cell * 0.5f, 0f, yMax, null);
        float ring = arena.waterWidthCells * cell;
        return BoxCorners((w - 2) * cell * 0.5f + ring, (h - 2) * cell * 0.5f + ring,
                          arena.waterLevel - arena.waterDepth, arena.waterLevel, pts);
    }

    static Vector3[] BoxCorners(float halfX, float halfZ, float yMin, float yMax, Vector3[] append)
    {
        int start = append != null ? append.Length : 0;
        var pts = new Vector3[start + 8];
        if (append != null) append.CopyTo(pts, 0);
        for (int i = 0; i < 8; i++)
            pts[start + i] = new Vector3((i & 1) == 0 ? -halfX : halfX,
                                         (i & 2) == 0 ? yMin : yMax,
                                         (i & 4) == 0 ? -halfZ : halfZ);
        return pts;
    }

    /// <summary>
    /// Titik fokus yang dituju: posisi karakter di lantai, dibatasi agar pandangan tetap di dalam arena.
    /// </summary>
    bool TryGetFollowGoal(out Vector3 goal)
    {
        goal = Vector3.zero;
        if (followTarget == null)
        {
            var player = FindAnyObjectByType<PlayerInputController>();
            if (player != null) followTarget = player.transform;
        }
        if (followTarget == null) return false;

        Vector3 center = arena.transform.position;
        goal = new Vector3(followTarget.position.x, center.y, followTarget.position.z);
        if (!clampToArena) return true;

        int w = arena.HasGrid ? arena.Width : arena.width;
        int h = arena.HasGrid ? arena.Height : arena.height;
        float halfX = w * arena.CellSize * 0.5f + clampPadding;
        float halfZ = h * arena.CellSize * 0.5f + clampPadding;

        float tanV = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        float p = pitch * Mathf.Deg2Rad;
        float halfFov = fieldOfView * 0.5f * Mathf.Deg2Rad;
        float camHeight = followDistance * Mathf.Sin(p);
        float camBack = followDistance * Mathf.Cos(p);

        // Lebar terlihat di lantai pada kedalaman titik fokus.
        float visX = followDistance * tanV * cam.aspect;
        // Jarak (sumbu Z) dari fokus ke tepi bawah / atas layar di lantai.
        float nearZ = camHeight / Mathf.Tan(p + halfFov) - camBack;            // negatif: di depan kamera, dekat
        float topAngle = p - halfFov;
        float farZ = topAngle > 0.01f ? camHeight / Mathf.Tan(topAngle) - camBack : float.PositiveInfinity;

        goal.x = ClampSpan(goal.x, center.x - halfX + visX, center.x + halfX - visX);
        goal.z = ClampSpan(goal.z, center.z - halfZ - nearZ, center.z + halfZ - farZ);
        return true;
    }

    /// <summary>Clamp ke [min, max]; jika pandangan lebih lebar dari arena (min > max), pakai tengah kedua batas.</summary>
    static float ClampSpan(float v, float min, float max)
    {
        if (float.IsInfinity(max) || float.IsNaN(max)) return Mathf.Max(v, min);
        if (min > max) return (min + max) * 0.5f;
        return Mathf.Clamp(v, min, max);
    }

    /// <summary>
    /// Offset s di sepanjang sumbu layar <paramref name="axis"/> sehingga sisa ruang ke batas positif
    /// (<paramref name="limitPos"/>) sama dengan sisa ruang ke batas negatif (<paramref name="limitNeg"/>).
    /// Batas dalam satuan tan (x/z). Selisihnya turun monoton terhadap s → bisection.
    /// </summary>
    static float CenterOffset(Vector3[] pts, Vector3 axis, Vector3 forward, float distance, float limitPos, float limitNeg)
    {
        int count = pts.Length;
        var u = new float[count];
        var depth = new float[count];
        float lo = float.MaxValue, hi = float.MinValue;
        float maxDepth = 0f;
        for (int i = 0; i < count; i++)
        {
            var p = pts[i];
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
            for (int i = 0; i < count; i++)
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
