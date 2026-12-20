using System.Collections.Generic;
using UnityEngine;

/// <summary>Power-up yang memberi efek ke karakter yang masuk ke petaknya.</summary>
public class PowerUp : MonoBehaviour
{
    public enum Kind { Bomb, Fire, Speed }

    public static readonly List<PowerUp> All = new List<PowerUp>();

    public Kind kind;

    [Header("Batas maksimal")]
    public int maxBombsCap = 8;
    public int fireRangeCap = 8;
    public float speedStep = 0.75f;
    public float speedCap = 6f;

    public Vector2Int GridPos { get; private set; }

    void Awake()
    {
        GridPos = ArenaGenerator.WorldToGrid(transform.position);
        All.Add(this);
    }

    void OnDestroy()
    {
        All.Remove(this);
    }

    public static PowerUp At(Vector2Int p)
    {
        foreach (var pu in All)
            if (pu.GridPos == p) return pu;
        return null;
    }

    public void ApplyTo(Character c)
    {
        switch (kind)
        {
            case Kind.Bomb:
                c.Placer.maxBombs = Mathf.Min(c.Placer.maxBombs + 1, maxBombsCap);
                break;
            case Kind.Fire:
                c.Placer.fireRange = Mathf.Min(c.Placer.fireRange + 1, fireRangeCap);
                break;
            case Kind.Speed:
                c.Mover.moveSpeed = Mathf.Min(c.Mover.moveSpeed + speedStep, speedCap);
                break;
        }
        AudioManager.Play(AudioManager.Sfx.PowerUp);
        Remove();
    }

    // Dihapus dari daftar sekarang juga, karena Destroy baru terjadi di akhir frame.
    public void Remove()
    {
        All.Remove(this);
        Destroy(gameObject);
    }
}
