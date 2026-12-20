using UnityEngine;

/// <summary>Meneruskan status gerak GridMover ke parameter Animator.</summary>
[RequireComponent(typeof(GridMover))]
public class CharacterAnimator : MonoBehaviour
{
    [Tooltip("Berapa lama 'Moving' tetap true setelah karakter berhenti. " +
             "Mencegah animasi tersendat ke Idle sesaat di setiap petak saat tombol ditahan.")]
    public float stopDelay = 0.1f;

    GridMover mover;
    Animator animator;
    float normalSpeed;
    float stillTimer;
    bool finished;

    void Awake()
    {
        mover = GetComponent<GridMover>();
        animator = GetComponentInChildren<Animator>();
        normalSpeed = mover.moveSpeed;
        stillTimer = stopDelay; // mulai dari Idle
    }

    // LateUpdate: dibaca setelah PlayerInput dan GridMover selesai di Update.
    void LateUpdate()
    {
        if (finished) return;

        stillTimer = mover.IsMoving ? 0f : stillTimer + Time.deltaTime;
        bool moving = stillTimer < stopDelay;

        animator.SetBool("Moving", moving);
        animator.SetBool("Fast", mover.moveSpeed > normalSpeed + 0.01f);
    }

    public void PlayDeath() { Finish("Die"); }

    public void PlayWin() { Finish("Win"); }

    public void PlayLose() { Finish("Lose"); }

    void Finish(string trigger)
    {
        if (finished) return;
        finished = true;
        animator.SetBool("Moving", false);
        animator.SetTrigger(trigger);
    }
}
