using UnityEngine;

/// <summary>
/// Gerakan 4 arah yang mulus di atas grid arena. Generik: dipakai player maupun musuh.
/// Sumber arah (keyboard, AI, pemain ke-2) cukup memanggil SetInput() setiap frame.
///
/// Aturan:
/// - Hanya bergerak di sepanjang satu sumbu; posisi di sumbu lain selalu di tengah baris/kolom.
/// - Tidak bisa masuk petak yang tidak IsPassable (tembok, bata, penghalang seperti bom).
/// - Saat berbelok dan posisi belum pas di tengah petak, karakter dibantu digeser ke tengah
///   selama jaraknya <= cornerAssist.
/// - Jika arah utama terhalang, arah cadangan dipakai (mis. tahan Atas+Kiri di lorong vertikal:
///   tetap naik, lalu belok kiri begitu ada celah).
/// </summary>
[DisallowMultipleComponent]
public class GridMover : MonoBehaviour
{
    [Tooltip("Arena tempat karakter bergerak. Kosong = dicari otomatis.")]
    public ArenaGenerator arena;
    [Tooltip("Animator karakter. Kosong = dicari otomatis.")]
    public CharacterAnimator characterAnimator;

    [Header("Movement")]
    [Tooltip("Kecepatan dasar dalam petak per detik.")]
    [Min(0.1f)] public float moveSpeed = 3.5f;
    [Tooltip("Pengali kecepatan (diubah power-up). > 1 memakai animasi Running Fast.")]
    [Min(0.1f)] public float speedMultiplier = 1f;
    [Tooltip("Jarak maksimum (dalam petak) karakter dibantu ke tengah petak saat berbelok.")]
    [Range(0.05f, 0.5f)] public float cornerAssist = 0.4f;
    [Tooltip("Kecepatan memutar badan ke arah jalan (derajat per detik).")]
    [Min(0f)] public float turnSpeed = 900f;
    [Tooltip("Pas-kan posisi ke tengah petak terdekat saat mulai.")]
    public bool snapToCellOnStart = true;

    Vector2Int primaryInput, secondaryInput;
    Vector2Int facing = Vector2Int.down;

    public bool IsMoving { get; private set; }
    public Vector2Int Facing => facing;
    public float CurrentSpeed => moveSpeed * speedMultiplier;
    public Vector2Int CurrentCell => arena != null ? arena.WorldToGrid(transform.position) : Vector2Int.zero;

    /// <summary>Arah yang diinginkan frame ini. Nilai harus salah satu dari 4 arah atau nol.</summary>
    public void SetInput(Vector2Int primary, Vector2Int secondary = default)
    {
        primaryInput = Clamp4(primary);
        secondaryInput = Clamp4(secondary);
    }

    public void Stop() => SetInput(Vector2Int.zero, Vector2Int.zero);

    /// <summary>Pindahkan langsung ke tengah petak (spawn / respawn).</summary>
    public void Teleport(Vector2Int cell)
    {
        if (arena == null) return;
        transform.position = arena.GridToWorld(cell);
        Stop();
    }

    void Awake()
    {
        if (arena == null) arena = FindAnyObjectByType<ArenaGenerator>();
        if (characterAnimator == null) characterAnimator = GetComponent<CharacterAnimator>();
        var f = transform.forward;
        facing = Mathf.Abs(f.x) > Mathf.Abs(f.z)
            ? new Vector2Int(f.x > 0 ? 1 : -1, 0)
            : new Vector2Int(0, f.z > 0 ? 1 : -1);
    }

    void Start()
    {
        if (arena != null && snapToCellOnStart)
            transform.position = arena.GridToWorld(arena.WorldToGrid(transform.position));
    }

    void OnDisable()
    {
        Stop();
        IsMoving = false;
        if (characterAnimator != null) characterAnimator.IsMoving = false;
    }

    void Update()
    {
        if (arena == null) return;

        float cell = arena.CellSize;
        // Batasi langkah per frame supaya tidak pernah melompati setengah petak (aman saat frame drop).
        float step = Mathf.Min(CurrentSpeed * cell * Time.deltaTime, 0.45f * cell);

        Vector2Int moved = Vector2Int.zero;
        if (primaryInput != Vector2Int.zero && TryMove(primaryInput, step)) moved = primaryInput;
        else if (secondaryInput != Vector2Int.zero && TryMove(secondaryInput, step)) moved = secondaryInput;

        IsMoving = moved != Vector2Int.zero;
        if (IsMoving) facing = moved;
        else if (primaryInput != Vector2Int.zero) facing = primaryInput; // menoleh ke arah yang ditekan walau terhalang

        var targetRot = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.y), Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * Time.deltaTime);

        if (characterAnimator != null)
        {
            characterAnimator.IsMoving = IsMoving;
            characterAnimator.IsFast = speedMultiplier > 1.001f;
        }
    }

    bool TryMove(Vector2Int dir, float step)
    {
        float cell = arena.CellSize;
        float eps = 0.001f * cell;

        Vector3 pos = transform.position;
        Vector2Int current = arena.WorldToGrid(pos);
        Vector3 delta = pos - arena.GridToWorld(current);

        Vector3 dir3 = new Vector3(dir.x, 0f, dir.y);
        Vector3 perpAxis = dir.x != 0 ? Vector3.forward : Vector3.right;
        float along = Vector3.Dot(delta, dir3);    // > 0: sudah melewati tengah petak ke arah dir
        float perp = Vector3.Dot(delta, perpAxis); // jarak dari garis tengah baris/kolom

        if (!arena.IsPassable(current + dir))
        {
            // Petak depan terhalang: hanya boleh maju sampai tengah petak sekarang.
            if (Mathf.Abs(perp) > eps || along >= -eps) return false;
            transform.position = pos + dir3 * Mathf.Min(step, -along);
            return true;
        }

        float remaining = step;
        if (Mathf.Abs(perp) > eps)
        {
            // Bantuan belok: geser dulu ke tengah baris/kolom, sisa langkah dipakai maju.
            if (Mathf.Abs(perp) > cornerAssist * cell) return false;
            float slide = Mathf.Min(remaining, Mathf.Abs(perp));
            pos -= perpAxis * (Mathf.Sign(perp) * slide);
            remaining -= slide;
        }
        pos += dir3 * remaining;
        transform.position = pos;
        return true;
    }

    static Vector2Int Clamp4(Vector2Int d)
    {
        if (d.x != 0) return new Vector2Int(d.x > 0 ? 1 : -1, 0);
        if (d.y != 0) return new Vector2Int(0, d.y > 0 ? 1 : -1);
        return Vector2Int.zero;
    }
}
