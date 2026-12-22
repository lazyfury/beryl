namespace Engine.Platform;

/// <summary>Width and height in pixels.</summary>
/// <param name="Width">Width in pixels; must be positive.</param>
/// <param name="Height">Height in pixels; must be positive.</param>
public readonly record struct WindowSize(int Width, int Height);
