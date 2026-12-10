using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Membaca input pemain (Input System) dan meneruskannya ke GridMover.
/// Binding disimpan per komponen sehingga pemain ke-2 cukup memakai prefab yang sama
/// dengan binding berbeda di Inspector.
/// </summary>
[RequireComponent(typeof(GridMover))]
public class PlayerInputController : MonoBehaviour
{
    [Tooltip("Gerak 4 arah. Default: WASD + panah.")]
    public InputAction move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
    [Tooltip("Taruh bom. Default: Spasi.")]
    public InputAction placeBomb = new InputAction("PlaceBomb", InputActionType.Button);

    GridMover mover;
    BombPlacer bombPlacer;
    bool prevX, prevY, newestIsX;

    void Reset() => SetDefaultBindings();

    [ContextMenu("Set Default Bindings (WASD + Arrows, Space)")]
    public void SetDefaultBindings()
    {
        SetDefaultMoveBindings();
        SetDefaultBombBindings();
    }

    void SetDefaultMoveBindings()
    {
        move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
        move.AddCompositeBinding("2DVector(mode=1)") // mode 1 = Digital: tiap sumbu -1/0/1
            .With("Up", "<Keyboard>/w").With("Up", "<Keyboard>/upArrow")
            .With("Down", "<Keyboard>/s").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/a").With("Left", "<Keyboard>/leftArrow")
            .With("Right", "<Keyboard>/d").With("Right", "<Keyboard>/rightArrow");
    }

    void SetDefaultBombBindings()
    {
        placeBomb = new InputAction("PlaceBomb", InputActionType.Button);
        placeBomb.AddBinding("<Keyboard>/space");
    }

    void Awake()
    {
        mover = GetComponent<GridMover>();
        bombPlacer = GetComponent<BombPlacer>();
        if (move == null || move.bindings.Count == 0) SetDefaultMoveBindings();
        if (placeBomb == null || placeBomb.bindings.Count == 0) SetDefaultBombBindings();
    }

    void OnEnable()
    {
        move.Enable();
        placeBomb.Enable();
    }

    void OnDisable()
    {
        move.Disable();
        placeBomb.Disable();
        if (mover != null) mover.Stop();
    }

    void Update()
    {
        if (GamePause.IsPaused) return;
        if (bombPlacer != null && placeBomb.WasPressedThisFrame()) bombPlacer.TryPlaceBomb();

        Vector2 v = move.ReadValue<Vector2>();
        int x = v.x > 0.5f ? 1 : v.x < -0.5f ? -1 : 0;
        int y = v.y > 0.5f ? 1 : v.y < -0.5f ? -1 : 0;
        bool hasX = x != 0, hasY = y != 0;

        // Arah yang paling baru ditekan jadi arah utama, arah lain jadi cadangan.
        if (hasX && !prevX) newestIsX = true;
        if (hasY && !prevY) newestIsX = false;
        if (!hasY) newestIsX = true;
        else if (!hasX) newestIsX = false;
        prevX = hasX;
        prevY = hasY;

        var dx = new Vector2Int(x, 0);
        var dy = new Vector2Int(0, y);
        if (hasX && hasY) mover.SetInput(newestIsX ? dx : dy, newestIsX ? dy : dx);
        else mover.SetInput(hasX ? dx : dy, Vector2Int.zero);
    }
}
