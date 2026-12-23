using Engine.Mathematics;

namespace Engine.Procedural.Prototypes;

/// <summary>Shared graybox/prototype palette colors and default texture settings.</summary>
public static class PrototypePalette
{
    /// <summary>Neutral light gray for floors/boxes.</summary>
    public static Color LightGray => Color.FromBytes(196, 202, 212);

    /// <summary>Neutral mid gray for walls/blocks.</summary>
    public static Color MidGray => Color.FromBytes(128, 136, 152);

    /// <summary>Dark slate for grid lines/shadows.</summary>
    public static Color DarkGray => Color.FromBytes(62, 72, 92);

    /// <summary>Floor base color.</summary>
    public static Color Floor => Color.FromBytes(110, 124, 150);

    /// <summary>Wall base color.</summary>
    public static Color Wall => Color.FromBytes(150, 158, 174);

    /// <summary>Ramp/stairs accent color.</summary>
    public static Color Ramp => Color.FromBytes(170, 156, 128);

    /// <summary>Player/spawn marker color.</summary>
    public static Color Spawn => Color.FromBytes(90, 210, 150);

    /// <summary>Goal/hazard marker color.</summary>
    public static Color Goal => Color.FromBytes(230, 110, 100);

    /// <summary>Prototype 2D sprite base color.</summary>
    public static Color Placeholder => Color.FromBytes(200, 206, 216);

    /// <summary>Default grid texture size in pixels.</summary>
    public const int DefaultTextureSize = 256;

    /// <summary>Default grid/checker cell size in pixels.</summary>
    public const int DefaultCellSize = 32;
}
