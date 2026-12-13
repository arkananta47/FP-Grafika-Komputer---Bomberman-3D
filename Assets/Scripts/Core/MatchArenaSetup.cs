using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Menerapkan konfigurasi map dan jumlah pemain dari <see cref="MatchConfig"/> ke arena
/// serta menempatkan/memunculkan karakter di spawn point masing-masing.
/// </summary>
public static class MatchArenaSetup
{
    static readonly Color[] SlotColors =
    {
        new Color(0.24f, 0.70f, 1.00f), // Slot 0: P1 (biru)
        new Color(0.92f, 0.22f, 0.20f), // Slot 1: P2 / CPU 1 (merah)
        new Color(0.18f, 0.78f, 0.34f), // Slot 2: CPU 2 (hijau)
        new Color(0.96f, 0.72f, 0.14f), // Slot 3: CPU 3 (kuning/emas)
    };

    public static Color GetSlotColor(int slotIndex) =>
        SlotColors[Mathf.Clamp(slotIndex, 0, SlotColors.Length - 1)];

    public static void ApplySelectedMap(ArenaGenerator arena)
    {
        if (arena == null) return;

        var map = MatchConfig.SelectedMapDefinition;
        if (map == null) return;

        // Jaga agar jumlah pemain selalu valid terhadap kapasitas map.
        if (!map.SupportsPlayerCount(MatchConfig.SelectedPlayerCount))
            MatchConfig.SetMap(map.Id);

        arena.width = map.Width;
        arena.height = map.Height;

        if (map.Id == MapId.ClassicIsland) return;

        var theme = MapThemeAssets.LoadTheme(map);
        if (theme == null) return;

        arena.floorMaterial = theme.FloorMaterial;
        arena.groundSideMaterial = theme.GroundSideMaterial;
        arena.waterMaterial = theme.WaterMaterial;

        if (theme.WallPrefab != null)
        {
            arena.wallPrefab = theme.WallPrefab;
            arena.wallMaterialOverride = null;
        }
        else
        {
            arena.wallMaterialOverride = theme.WallMaterial;
        }

        if (theme.BrickPrefab != null)
        {
            arena.brickPrefab = theme.BrickPrefab;
            arena.brickMaterialOverride = null;
        }
        else
        {
            arena.brickMaterialOverride = theme.BrickMaterial;
        }

        arena.brickVariants = null;
    }

    public static void SetupMatchParticipants(ArenaGenerator arena)
    {
        if (arena == null) return;

        var map = MatchConfig.SelectedMapDefinition;
        int maxAllowed = map != null ? map.MaxPlayers : MatchConfig.MaxPlayerCount;
        int playerCount = Mathf.Clamp(MatchConfig.SelectedPlayerCount, MatchConfig.MinPlayerCount, maxAllowed);
        var spawns = arena.GetSpawnOrder();

        var p1 = Object.FindAnyObjectByType<PlayerInputController>();
        var firstEnemy = Object.FindAnyObjectByType<EnemyAIController>();

        if (p1 != null)
            PlaceAtCell(p1.transform, arena, spawns[0]);

        if (firstEnemy == null) return;

        PlaceAtCell(firstEnemy.transform, arena, spawns[1]);
        firstEnemy.slotIndex = 1;
        firstEnemy.forceAIOnly = false;

        if (playerCount <= 2) return;

        // Kloning karakter bot tambahan dengan forceAIOnly aktif sebelum Awake() bot dijalankan oleh Instantiate().
        for (int slot = 2; slot < playerCount && slot < spawns.Length; slot++)
        {
            bool prevForceAI = firstEnemy.forceAIOnly;
            firstEnemy.forceAIOnly = true;
            var botGo = Object.Instantiate(firstEnemy.gameObject);
            firstEnemy.forceAIOnly = prevForceAI;

            botGo.name = $"Enemy_{slot + 1}";
            PlaceAtCell(botGo.transform, arena, spawns[slot]);

            if (botGo.TryGetComponent<PlayerInputController>(out var extraInput))
                Object.Destroy(extraInput);
            if (botGo.TryGetComponent<EnemyAIController>(out var ai))
            {
                ai.forceAIOnly = true;
                ai.enabled = true;
                ai.slotIndex = slot;
                ai.arena = arena;
            }
            if (botGo.TryGetComponent<GridMover>(out var mover))
                mover.arena = arena;
            if (botGo.TryGetComponent<CharacterHealth>(out var health))
                health.arena = arena;
            if (botGo.TryGetComponent<BombPlacer>(out var placer))
            {
                placer.arena = arena;
                placer.bombColor = GetSlotColor(slot);
            }

            ApplyCharacterTint(botGo, GetSlotColor(slot));
        }
    }

    static void PlaceAtCell(Transform tr, ArenaGenerator arena, Vector2Int cell)
    {
        Vector3 pos = arena.GridToWorld(cell);
        Vector3 toCenter = arena.transform.position - pos;
        toCenter.y = 0f;
        Quaternion rot = toCenter.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(toCenter.normalized, Vector3.up)
            : tr.rotation;
        tr.SetPositionAndRotation(pos, rot);
    }

    static void ApplyCharacterTint(GameObject characterGo, Color primary)
    {
        var dark = primary * 0.65f;
        dark.a = 1f;
        var jacket = primary * 0.85f;
        jacket.a = 1f;

        var matMap = new Dictionary<Material, Material>();
        foreach (var renderer in characterGo.GetComponentsInChildren<Renderer>(true))
        {
            var shared = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < shared.Length; i++)
            {
                var src = shared[i];
                if (src == null) continue;
                string lower = src.name.ToLowerInvariant();
                if (!lower.Contains("pink") && !lower.Contains("jacket")) continue;

                if (!matMap.TryGetValue(src, out var inst))
                {
                    inst = new Material(src);
                    Color target = lower.Contains("d_pink") ? dark : lower.Contains("jacket") ? jacket : primary;
                    if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", target);
                    if (inst.HasProperty("_Color")) inst.SetColor("_Color", target);
                    matMap[src] = inst;
                }
                shared[i] = inst;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = shared;
        }
    }
}
