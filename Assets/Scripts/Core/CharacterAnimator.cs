using UnityEngine;

/// <summary>
/// Jembatan antara logika karakter (player / musuh) dan Animator Controller.
/// Script lain cukup mengisi IsMoving / IsFast dan memanggil PlayDeath();
/// komponen ini yang mengurus parameter Animator dan idle acak.
///
/// Parameter Animator yang dipakai:
///   Moving (bool), Fast (bool), Die (trigger), IdleBreak (trigger), IdleVariant (int 0 = Sad, 1 = Warrior)
/// </summary>
[DisallowMultipleComponent]
public class CharacterAnimator : MonoBehaviour
{
    static readonly int MovingHash = Animator.StringToHash("Moving");
    static readonly int FastHash = Animator.StringToHash("Fast");
    static readonly int DieHash = Animator.StringToHash("Die");
    static readonly int IdleBreakHash = Animator.StringToHash("IdleBreak");
    static readonly int IdleVariantHash = Animator.StringToHash("IdleVariant");
    static readonly int IdleStateHash = Animator.StringToHash("Idle");

    [Tooltip("Animator pada model (anak dari objek ini).")]
    public Animator animator;

    [Tooltip("Lama diam di state Idle sebelum memainkan idle variasi (detik).")]
    [Min(0.5f)] public float idleBreakDelay = 5f;

    [Tooltip("Jumlah idle variasi di Animator (IdleVariant 0..count-1).")]
    [Min(1)] public int idleVariantCount = 2;

    float idleTimer;
    bool isDead;

    public bool IsMoving { get; set; }
    public bool IsFast { get; set; }
    public bool IsDead => isDead;

    void Reset() => animator = GetComponentInChildren<Animator>();

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false; // posisi hanya diatur oleh script gerakan
    }

    void Update()
    {
        if (animator == null || isDead) return;

        animator.SetBool(MovingHash, IsMoving);
        animator.SetBool(FastHash, IsFast);

        // Hitung waktu diam hanya saat benar-benar berada di state Idle (bukan sedang transisi).
        var state = animator.GetCurrentAnimatorStateInfo(0);
        bool inIdle = state.shortNameHash == IdleStateHash && !animator.IsInTransition(0);
        if (!inIdle || IsMoving)
        {
            idleTimer = 0f;
            return;
        }

        idleTimer += Time.deltaTime;
        if (idleTimer >= idleBreakDelay)
        {
            idleTimer = 0f;
            animator.SetInteger(IdleVariantHash, Random.Range(0, idleVariantCount));
            animator.SetTrigger(IdleBreakHash);
        }
    }

    /// <summary>Mainkan animasi mati (sekali, tidak loop). Setelah ini input animasi lain diabaikan.</summary>
    public void PlayDeath()
    {
        if (isDead || animator == null) return;
        isDead = true;
        IsMoving = false;
        animator.SetBool(MovingHash, false);
        animator.ResetTrigger(IdleBreakHash);
        animator.SetTrigger(DieHash);
    }

    /// <summary>Kembalikan ke kondisi awal (dipakai saat respawn / restart).</summary>
    public void ResetState()
    {
        isDead = false;
        IsMoving = false;
        IsFast = false;
        idleTimer = 0f;
        if (animator == null) return;
        animator.Rebind();
        animator.Update(0f);
    }
}
