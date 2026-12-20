using UnityEngine;

/// <summary>
/// Gerak dan rotasi karakter. Pemain memakai SetInput (gerak bebas),
/// bot memakai TryMove (tepat satu petak).
/// </summary>
public class GridMover : MonoBehaviour
{
    public float moveSpeed = 3f; // petak per detik
    public float turnSpeed = 720f; // derajat per detik

    [Tooltip("Lebar kotak tabrakan badan (petak). 1 = pas selebar lorong sehingga tidak bergeser saat menekan ke tembok.")]
    [Range(0.3f, 1f)] public float hitboxSize = 1f;

    public Vector2Int GridPos => freeMode ? ArenaGenerator.WorldToGrid(transform.position) : stepTarget;

    public bool IsMoving => freeMode ? movedThisFrame : transform.position != targetPosition;

    // Mode per petak (bot)
    Vector2Int stepTarget;
    Vector3 targetPosition;

    // Mode bebas (pemain)
    bool freeMode;
    Vector2Int input;
    bool movedThisFrame;

    Quaternion targetRotation;

    void Start()
    {
        stepTarget = ArenaGenerator.WorldToGrid(transform.position);
        targetPosition = ArenaGenerator.GridToWorld(stepTarget.x, stepTarget.y);
        transform.position = targetPosition;
        targetRotation = transform.rotation;
    }

    public void SetInput(Vector2Int dir)
    {
        freeMode = true;
        input = dir;
    }

    void UpdateFree()
    {
        movedThisFrame = false;
        if (input == Vector2Int.zero) return;

        Vector3 dir = new Vector3(input.x, 0f, input.y);
        targetRotation = Quaternion.LookRotation(dir);

        Vector3 from = transform.position;
        Vector3 to = from + dir * moveSpeed * Time.deltaTime;

        if (IsBlocked(to, from))
        {
            to = ContactPoint(from, to);
            if ((to - from).sqrMagnitude <= 1e-8f)
                to = CornerAssist(from, dir);
        }

        movedThisFrame = (to - from).sqrMagnitude > 1e-8f;
        transform.position = to;
    }

    /// <summary>Geser sedikit ke tengah lorong saat berbelok, supaya tidak tersangkut di sudut pilar.</summary>
    Vector3 CornerAssist(Vector3 from, Vector3 dir)
    {
        Vector3 aligned = input.x != 0
            ? new Vector3(from.x, from.y, Mathf.Round(from.z))
            : new Vector3(Mathf.Round(from.x), from.y, from.z);

        if ((aligned - from).sqrMagnitude <= 1e-6f) return from;

        if (IsBlocked(aligned + dir * 0.05f, aligned)) return from;

        Vector3 slide = Vector3.MoveTowards(from, aligned, moveSpeed * Time.deltaTime);
        return IsBlocked(slide, from) ? from : slide;
    }

    /// <summary>
    /// True jika badan di pos menabrak tembok, peti, atau bom. Bom yang sedang diinjak
    /// diabaikan, supaya karakter bisa keluar dari bom yang baru ditaruh.
    /// </summary>
    bool IsBlocked(Vector3 pos, Vector3 current)
    {
        var arena = ArenaGenerator.Instance;
        float h = hitboxSize / 2f - 0.001f; // toleransi supaya menempel tidak dianggap menabrak
        int minX = Mathf.RoundToInt(pos.x - h), maxX = Mathf.RoundToInt(pos.x + h);
        int minY = Mathf.RoundToInt(pos.z - h), maxY = Mathf.RoundToInt(pos.z + h);

        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
            {
                if (!arena.IsWalkable(x, y)) return true;
                var tile = new Vector2Int(x, y);
                if (Bomb.At(tile) != null && !Overlaps(current, tile)) return true;
            }
        return false;
    }

    bool Overlaps(Vector3 pos, Vector2Int tile)
    {
        float h = hitboxSize / 2f - 0.001f;
        return Mathf.Abs(pos.x - tile.x) < 0.5f + h && Mathf.Abs(pos.z - tile.y) < 0.5f + h;
    }

    /// <summary>Posisi terjauh tanpa menabrak: sisi depan badan tepat di tepi petak penghalang.</summary>
    Vector3 ContactPoint(Vector3 from, Vector3 to)
    {
        float h = hitboxSize / 2f;
        float hProbe = h - 0.001f;
        Vector3 result = from;
        if (input.x != 0)
        {
            float front = from.x + input.x * hProbe;
            float edge = Mathf.Round(front) + input.x * 0.5f;
            float contact = edge - input.x * h;
            result.x = input.x > 0 ? Mathf.Min(to.x, contact) : Mathf.Max(to.x, contact);
            if ((result.x - from.x) * input.x < 0f) result.x = from.x; // jangan mundur
        }
        else
        {
            float front = from.z + input.y * hProbe;
            float edge = Mathf.Round(front) + input.y * 0.5f;
            float contact = edge - input.y * h;
            result.z = input.y > 0 ? Mathf.Min(to.z, contact) : Mathf.Max(to.z, contact);
            if ((result.z - from.z) * input.y < 0f) result.z = from.z;
        }
        return IsBlocked(result, from) ? from : result;
    }

    public bool TryMove(Vector2Int dir)
    {
        if (IsMoving || dir == Vector2Int.zero) return false;

        targetRotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));

        Vector2Int next = stepTarget + dir;
        if (!ArenaGenerator.Instance.IsWalkable(next.x, next.y)) return false;
        if (Bomb.At(next) != null) return false;

        stepTarget = next;
        targetPosition = ArenaGenerator.GridToWorld(next.x, next.y);
        return true;
    }

    void UpdateStep()
    {
        transform.position = Vector3.MoveTowards(transform.position, targetPosition, moveSpeed * Time.deltaTime);
    }

    void Update()
    {
        if (freeMode) UpdateFree();
        else UpdateStep();

        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
    }
}
