using System;
using UnityEngine;

/// <summary>Identifier untuk setiap arena yang tersedia di game.</summary>
public enum MapId
{
    ClassicIsland = 0,
    SmallArena = 1,
    LargeArena = 2,
}

/// <summary>
/// Definisi lengkap satu map: dimensi grid, kapasitas pemain, info UI, dan palet tema visual.
/// </summary>
[Serializable]
public sealed class MapDefinition
{
    public MapId Id { get; }
    public int Index { get; }
    public string DisplayName { get; }
    public string Subtitle { get; }
    public string ShapeLabel { get; }
    public int Width { get; }
    public int Height { get; }
    public int MinPlayers { get; }
    public int MaxPlayers { get; }
    public string ThemeKey { get; }

    public Color FloorColorA { get; }
    public Color FloorColorB { get; }
    public Color WallColor { get; }
    public Color BrickColor { get; }
    public Color GroundLipColor { get; }
    public Color GroundCliffColor { get; }
    public Color WaterShallowColor { get; }
    public Color WaterDeepColor { get; }

    public string CapacityLabel => MinPlayers == MaxPlayers
        ? $"MAX {MaxPlayers} PLAYERS"
        : $"{MinPlayers}-{MaxPlayers} PLAYERS";

    public MapDefinition(
        MapId id,
        int index,
        string displayName,
        string subtitle,
        string shapeLabel,
        int width,
        int height,
        int minPlayers,
        int maxPlayers,
        string themeKey,
        Color floorColorA,
        Color floorColorB,
        Color wallColor,
        Color brickColor,
        Color groundLipColor,
        Color groundCliffColor,
        Color waterShallowColor,
        Color waterDeepColor)
    {
        Id = id;
        Index = index;
        DisplayName = displayName;
        Subtitle = subtitle;
        ShapeLabel = shapeLabel;
        Width = width;
        Height = height;
        MinPlayers = minPlayers;
        MaxPlayers = maxPlayers;
        ThemeKey = themeKey;
        FloorColorA = floorColorA;
        FloorColorB = floorColorB;
        WallColor = wallColor;
        BrickColor = brickColor;
        GroundLipColor = groundLipColor;
        GroundCliffColor = groundCliffColor;
        WaterShallowColor = waterShallowColor;
        WaterDeepColor = waterDeepColor;
    }

    public bool SupportsPlayerCount(int playerCount) =>
        playerCount >= MinPlayers && playerCount <= MaxPlayers;

    public string GetUnavailableReason(int playerCount)
    {
        if (SupportsPlayerCount(playerCount)) return string.Empty;
        return $"{DisplayName} supports max {MaxPlayers} players (not available for {playerCount} players).";
    }
}

/// <summary>
/// Katalog terpusat semua map yang bisa dipilih pemain beserta aturan kapasitasnya.
/// </summary>
public static class MapCatalog
{
    static readonly MapDefinition[] AllMaps =
    {
        new MapDefinition(
            id: MapId.ClassicIsland,
            index: 0,
            displayName: "MAP 1: CLASSIC ISLAND",
            subtitle: "Balanced green island with forest obstacles",
            shapeLabel: "13x11 • STANDARD",
            width: 13,
            height: 11,
            minPlayers: 2,
            maxPlayers: 4,
            themeKey: "Classic",
            floorColorA: new Color(0.16f, 0.51f, 0.18f),
            floorColorB: new Color(0.48f, 0.82f, 0.20f),
            wallColor: new Color(0.42f, 0.55f, 0.72f),
            brickColor: new Color(0.88f, 0.47f, 0.10f),
            groundLipColor: new Color(0.42f, 0.78f, 0.18f),
            groundCliffColor: new Color(0.46f, 0.28f, 0.14f),
            waterShallowColor: new Color(0.30f, 0.80f, 0.95f),
            waterDeepColor: new Color(0.10f, 0.45f, 0.80f)),

        new MapDefinition(
            id: MapId.SmallArena,
            index: 1,
            displayName: "MAP 2: SMALL ARENA",
            subtitle: "Small & elongated desert canyon for 1v1 duels",
            shapeLabel: "11x7 • SMALL & ELONGATED",
            width: 11,
            height: 7,
            minPlayers: 2,
            maxPlayers: 2,
            themeKey: "SmallDesert",
            floorColorA: new Color(0.84f, 0.65f, 0.31f),
            floorColorB: new Color(0.94f, 0.80f, 0.49f),
            wallColor: new Color(0.70f, 0.41f, 0.24f),
            brickColor: new Color(0.82f, 0.30f, 0.16f),
            groundLipColor: new Color(0.92f, 0.78f, 0.46f),
            groundCliffColor: new Color(0.60f, 0.31f, 0.18f),
            waterShallowColor: new Color(0.16f, 0.85f, 0.74f),
            waterDeepColor: new Color(0.05f, 0.46f, 0.52f)),

        new MapDefinition(
            id: MapId.LargeArena,
            index: 2,
            displayName: "MAP 3: LARGE ARENA",
            subtitle: "Expansive frozen citadel built for up to 4 players",
            shapeLabel: "17x13 • LARGE ARENA",
            width: 17,
            height: 13,
            minPlayers: 2,
            maxPlayers: 4,
            themeKey: "LargeArctic",
            floorColorA: new Color(0.71f, 0.86f, 0.95f),
            floorColorB: new Color(0.88f, 0.95f, 0.99f),
            wallColor: new Color(0.34f, 0.46f, 0.64f),
            brickColor: new Color(0.28f, 0.58f, 0.78f),
            groundLipColor: new Color(0.84f, 0.94f, 0.99f),
            groundCliffColor: new Color(0.24f, 0.35f, 0.52f),
            waterShallowColor: new Color(0.20f, 0.48f, 0.88f),
            waterDeepColor: new Color(0.08f, 0.19f, 0.48f)),
    };

    public static int Count => AllMaps.Length;
    public static MapDefinition[] All => AllMaps;

    public static MapDefinition Get(MapId id)
    {
        for (int i = 0; i < AllMaps.Length; i++)
            if (AllMaps[i].Id == id) return AllMaps[i];
        return AllMaps[0];
    }

    public static MapDefinition GetByIndex(int index)
    {
        if (AllMaps.Length == 0) return null;
        int wrapped = ((index % AllMaps.Length) + AllMaps.Length) % AllMaps.Length;
        return AllMaps[wrapped];
    }
}
