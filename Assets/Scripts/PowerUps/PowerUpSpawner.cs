using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Menjatuhkan power-up secara acak di petak bata yang hancur.
/// </summary>
public class PowerUpSpawner : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public PowerUp prefab;
        [Tooltip("Bobot relatif terhadap entry lain.")]
        [Min(0f)] public float weight = 1f;
    }

    [Tooltip("Kosong = dicari otomatis.")]
    public ArenaGenerator arena;
    [Tooltip("Peluang bata yang hancur menjatuhkan power-up.")]
    [Range(0f, 1f)] public float dropChance = 0.3f;
    public Entry[] entries;

    void Awake()
    {
        if (arena == null) arena = FindAnyObjectByType<ArenaGenerator>();
    }

    void OnEnable()
    {
        if (arena != null) arena.BrickDestroyed += OnBrickDestroyed;
    }

    void OnDisable()
    {
        if (arena != null) arena.BrickDestroyed -= OnBrickDestroyed;
    }

    void OnBrickDestroyed(Vector2Int cell)
    {
        if (!Application.isPlaying || Random.value >= dropChance) return;
        var prefab = PickPrefab();
        if (prefab == null) return;
        var p = Instantiate(prefab, arena.GridToWorld(cell), Quaternion.identity, transform);
        p.name = $"{prefab.name}_{cell.x}_{cell.y}";
        p.Init(arena, cell);
    }

    PowerUp PickPrefab()
    {
        if (entries == null || entries.Length == 0) return null;
        float total = 0f;
        foreach (var e in entries) if (e.prefab != null) total += e.weight;
        if (total <= 0f) return null;
        float r = Random.value * total;
        foreach (var e in entries)
        {
            if (e.prefab == null) continue;
            r -= e.weight;
            if (r <= 0f) return e.prefab;
        }
        return null;
    }
}
