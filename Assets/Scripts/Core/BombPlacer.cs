using UnityEngine;

/// <summary>Kemampuan menaruh bom, dipakai pemain dan bot.</summary>
[RequireComponent(typeof(GridMover))]
public class BombPlacer : MonoBehaviour
{
    public GameObject bombPrefab;
    public int maxBombs = 1;
    public int fireRange = 2;
    public Color bombColor = new Color(0.92f, 0.49f, 0.81f, 1f);

    public int ActiveBombs { get; private set; }

    public bool CanPlace => enabled && ActiveBombs < maxBombs;

    public bool Place()
    {
        if (!CanPlace) return false;

        Vector2Int p = ArenaGenerator.WorldToGrid(transform.position);
        if (!ArenaGenerator.Instance.IsWalkable(p.x, p.y)) return false;
        if (Bomb.At(p) != null) return false;

        var go = Instantiate(bombPrefab, ArenaGenerator.GridToWorld(p.x, p.y), Quaternion.identity);
        var bomb = go.GetComponent<Bomb>();
        bomb.range = fireRange;
        bomb.Owner = this;
        bomb.SetColor(bombColor);
        ActiveBombs++;
        AudioManager.Play(AudioManager.Sfx.BombPlace);
        return true;
    }

    public void OnBombExploded()
    {
        ActiveBombs--;
    }
}
