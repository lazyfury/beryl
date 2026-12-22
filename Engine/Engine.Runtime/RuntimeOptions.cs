using Engine.Core;
using Engine.Mathematics;

namespace Engine.Runtime;

/// <summary>Configuration for the engine runtime.</summary>
public sealed class RuntimeOptions
{
    /// <summary>Settings for the fixed/variable game loop.</summary>
    public GameLoopOptions LoopOptions { get; init; } = new();

    /// <summary>
    /// Color used to clear the framebuffer each frame during Milestone 1.
    /// </summary>
    public Color ClearColor { get; init; } = new(0.08f, 0.09f, 0.12f, 1f);
}
