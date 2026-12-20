using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Mode 2 pemain: mengubah karakter Bot menjadi Player 2 (panah + Enter).</summary>
public class GameSetup : MonoBehaviour
{
    public Character player2;
    public string player2Name = "Player 2";

    // Awake: nama dan kontrol harus siap sebelum Start milik HUD dan Character.
    void Awake()
    {
        if (!GameSettings.TwoPlayers || player2 == null) return;

        var brain = player2.GetComponent<BotBrain>();
        if (brain != null) brain.enabled = false;

        var input = player2.gameObject.AddComponent<PlayerInput>();
        input.up = Key.UpArrow;
        input.down = Key.DownArrow;
        input.left = Key.LeftArrow;
        input.right = Key.RightArrow;
        input.bomb = Key.Enter;

        player2.displayName = player2Name;
    }
}
