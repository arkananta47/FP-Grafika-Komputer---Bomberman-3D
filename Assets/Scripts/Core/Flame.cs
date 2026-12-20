using System.Collections.Generic;
using UnityEngine;

/// <summary>Api ledakan di satu petak: mematikan karakter dan menghancurkan power-up.</summary>
public class Flame : MonoBehaviour
{
    public static readonly List<Flame> All = new List<Flame>();

    public float lifetime = 0.5f;

    public Vector2Int GridPos { get; private set; }

    float timer;

    void Awake()
    {
        GridPos = ArenaGenerator.WorldToGrid(transform.position);
        All.Add(this);

        var powerUp = PowerUp.At(GridPos);
        if (powerUp != null) powerUp.Remove();
    }

    void OnDestroy()
    {
        All.Remove(this);
    }

    public static bool At(Vector2Int p)
    {
        foreach (var f in All)
            if (f.GridPos == p) return true;
        return false;
    }

    void Update()
    {
        timer += Time.deltaTime;
        if (timer >= lifetime) Destroy(gameObject);
    }
}
