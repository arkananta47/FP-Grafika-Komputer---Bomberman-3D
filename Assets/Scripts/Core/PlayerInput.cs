using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Meneruskan input keyboard ke GridMover dan BombPlacer.</summary>
[RequireComponent(typeof(GridMover), typeof(BombPlacer))]
public class PlayerInput : MonoBehaviour
{
    public Key up = Key.W;
    public Key down = Key.S;
    public Key left = Key.A;
    public Key right = Key.D;
    public Key bomb = Key.Space;

    GridMover mover;
    BombPlacer placer;

    void Awake()
    {
        mover = GetComponent<GridMover>();
        placer = GetComponent<BombPlacer>();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (Time.timeScale == 0f) return; // sedang pause

        if (kb[bomb].wasPressedThisFrame) placer.Place();

        Vector2Int dir = Vector2Int.zero;
        if (kb[up].isPressed) dir = Vector2Int.up;
        else if (kb[down].isPressed) dir = Vector2Int.down;
        else if (kb[left].isPressed) dir = Vector2Int.left;
        else if (kb[right].isPressed) dir = Vector2Int.right;

        mover.SetInput(dir);
    }
}
