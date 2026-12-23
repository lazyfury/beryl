using System.Numerics;
using Engine.Scene;

namespace Engine.Rendering;

/// <summary>
/// Box-shaped 2D shadow occluder for <see cref="Lighting2DRenderer"/>. The box is centered on the
/// owning entity's local origin plus <see cref="Offset"/>, in local space, and transformed to world
/// space by the entity's transform (rotation/scale supported). It is invisible and only blocks light.
/// </summary>
public sealed class BoxOccluder2D : Component
{
    private Vector2 _size = Vector2.One;
    private Vector2 _offset = Vector2.Zero;

    /// <summary>Gets or sets the box size in local units (both components finite and positive). Defaults to 1×1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is not finite or not positive.</exception>
    public Vector2 Size
    {
        get => _size;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || value.X <= 0f || value.Y <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Occluder size must be finite and positive.");
            }

            _size = value;
        }
    }

    /// <summary>Gets or sets the local center offset in local units. Defaults to zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is not finite.</exception>
    public Vector2 Offset
    {
        get => _offset;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Occluder offset must be finite.");
            }

            _offset = value;
        }
    }
}
