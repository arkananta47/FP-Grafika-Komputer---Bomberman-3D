using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Membaca input pemain (Input System) dan meneruskannya ke GridMover.
/// Binding disimpan per komponen sehingga pemain ke-2 cukup memakai prefab yang sama
/// dengan profil input berbeda (Player 1: WASD + Space, Player 2: Arrow + Enter).
/// </summary>
[RequireComponent(typeof(GridMover))]
public class PlayerInputController : MonoBehaviour
{
    public enum InputProfile
    {
        Default = 0,
        Player1 = 1,
        Player2 = 2,
    }

    [Tooltip("Profil kontrol pemain. Default otomatis menjadi Player1 saat mode multiplayer lokal.")]
    [SerializeField] InputProfile profile = InputProfile.Default;

    [Tooltip("Gerak 4 arah. Default: WASD + panah.")]
    public InputAction move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
    [Tooltip("Taruh bom. Default: Spasi.")]
    public InputAction placeBomb = new InputAction("PlaceBomb", InputActionType.Button);

    public InputProfile Profile => profile;

    GridMover mover;
    BombPlacer bombPlacer;
    bool prevX, prevY, newestIsX;

    void Reset() => SetDefaultBindings();

    [ContextMenu("Set Default Bindings (WASD + Arrows, Space)")]
    public void SetDefaultBindings()
    {
        profile = InputProfile.Default;
        SetDefaultMoveBindings();
        SetDefaultBombBindings();
    }

    [ContextMenu("Set Player 1 Bindings (WASD, Space)")]
    public void SetPlayer1Bindings() => SetProfile(InputProfile.Player1);

    [ContextMenu("Set Player 2 Bindings (Arrows, Enter)")]
    public void SetPlayer2Bindings() => SetProfile(InputProfile.Player2);

    /// <summary>Ganti profil input pemain (Default, Player1: WASD+Space, Player2: Arrows+Enter).</summary>
    public void SetProfile(InputProfile newProfile)
    {
        bool wasEnabled = enabled && gameObject.activeInHierarchy;
        if (wasEnabled)
        {
            move?.Disable();
            placeBomb?.Disable();
        }

        profile = newProfile;
        switch (profile)
        {
            case InputProfile.Player1:
                move = new InputAction("Move_P1", InputActionType.Value, expectedControlType: "Vector2");
                move.AddCompositeBinding("2DVector(mode=1)")
                    .With("Up", "<Keyboard>/w")
                    .With("Down", "<Keyboard>/s")
                    .With("Left", "<Keyboard>/a")
                    .With("Right", "<Keyboard>/d");
                placeBomb = new InputAction("PlaceBomb_P1", InputActionType.Button);
                placeBomb.AddBinding("<Keyboard>/space");
                break;

            case InputProfile.Player2:
                move = new InputAction("Move_P2", InputActionType.Value, expectedControlType: "Vector2");
                move.AddCompositeBinding("2DVector(mode=1)")
                    .With("Up", "<Keyboard>/upArrow")
                    .With("Down", "<Keyboard>/downArrow")
                    .With("Left", "<Keyboard>/leftArrow")
                    .With("Right", "<Keyboard>/rightArrow");
                placeBomb = new InputAction("PlaceBomb_P2", InputActionType.Button);
                placeBomb.AddBinding("<Keyboard>/enter");
                placeBomb.AddBinding("<Keyboard>/numpadEnter");
                break;

            default:
                SetDefaultMoveBindings();
                SetDefaultBombBindings();
                break;
        }

        prevX = prevY = false;
        if (wasEnabled)
        {
            move.Enable();
            placeBomb.Enable();
        }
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
        if (!enabled) return;

        if (profile == InputProfile.Default && MatchConfig.IsMultiplayer)
            SetProfile(InputProfile.Player1);
        else if (profile != InputProfile.Default)
            SetProfile(profile);
        else
        {
            if (move == null || move.bindings.Count == 0) SetDefaultMoveBindings();
            if (placeBomb == null || placeBomb.bindings.Count == 0) SetDefaultBombBindings();
        }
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
