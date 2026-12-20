using UnityEngine;

/// <summary>Status karakter (pemain atau bot): hidup/mati, power-up, dan menang/kalah.</summary>
[RequireComponent(typeof(GridMover), typeof(BombPlacer))]
public class Character : MonoBehaviour
{
    public string displayName = "Player";
    public Sprite portrait;

    public bool IsAlive { get; private set; } = true;
    public GridMover Mover { get; private set; }
    public BombPlacer Placer { get; private set; }

    CharacterAnimator anim;

    void Awake()
    {
        Mover = GetComponent<GridMover>();
        Placer = GetComponent<BombPlacer>();
        anim = GetComponent<CharacterAnimator>();
    }

    void Start()
    {
        if (GameManager.Instance != null) GameManager.Instance.Register(this);
    }

    void Update()
    {
        if (!IsAlive) return;

        Vector2Int tile = ArenaGenerator.WorldToGrid(transform.position);

        if (Flame.At(tile)) { Die(); return; }

        var powerUp = PowerUp.At(tile);
        if (powerUp != null) powerUp.ApplyTo(this);
    }

    public void Die()
    {
        if (!IsAlive) return;
        if (GameManager.Instance != null && GameManager.Instance.IsOver) return;
        IsAlive = false;
        Debug.Log(displayName + " terkena ledakan di petak " + ArenaGenerator.WorldToGrid(transform.position)
                  + " (detik ke-" + Time.time.ToString("F1") + ")");
        StopControl();
        AudioManager.Play(AudioManager.Sfx.Death);
        if (anim != null) anim.PlayDeath();
        if (GameManager.Instance != null) GameManager.Instance.NotifyDeath();
    }

    public void Win()
    {
        StopControl();
        if (anim != null) anim.PlayWin();
    }

    public void Lose()
    {
        StopControl();
        if (anim != null) anim.PlayLose();
    }

    void StopControl()
    {
        var input = GetComponent<PlayerInput>();
        if (input != null) input.enabled = false;
        var brain = GetComponent<BotBrain>();
        if (brain != null) brain.enabled = false;
        Placer.enabled = false;
        Mover.enabled = false;
    }
}
