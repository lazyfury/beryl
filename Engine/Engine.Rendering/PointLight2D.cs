using Engine.Mathematics;
using Engine.Scene;

namespace Engine.Rendering;

/// <summary>
/// Colored 2D point light component rendered by <see cref="Lighting2DRenderer"/>. The light position
/// is the owning entity's world-space transform origin; it illuminates a circle of <see cref="Radius"/>
/// world units with smooth radial falloff and optional hard shadows from <see cref="BoxOccluder2D"/>.
/// </summary>
public sealed class PointLight2D : Component
{
    private Color _color = Color.FromBytes(255, 220, 160);
    private float _radius = 4f;
    private float _intensity = 1f;

    /// <summary>Gets or sets the RGB light color (finite non-negative components; alpha ignored). Defaults to warm white.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is not finite or negative.</exception>
    public Color Color
    {
        get => _color;
        set
        {
            if (!float.IsFinite(value.R) || !float.IsFinite(value.G) ||
                !float.IsFinite(value.B) || !float.IsFinite(value.A) ||
                value.R < 0f || value.G < 0f || value.B < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Light color components must be finite and non-negative.");
            }

            _color = value;
        }
    }

    /// <summary>Gets or sets the illumination radius in world units (finite, greater than zero). Defaults to 4.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or not positive.</exception>
    public float Radius
    {
        get => _radius;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Light radius must be finite and greater than zero.");
            }

            _radius = value;
        }
    }

    /// <summary>Gets or sets the light intensity multiplier (finite, non-negative). Defaults to 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or negative.</exception>
    public float Intensity
    {
        get => _intensity;
        set
        {
            if (!float.IsFinite(value) || value < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Light intensity must be finite and non-negative.");
            }

            _intensity = value;
        }
    }

    /// <summary>Gets or sets whether the light contributes to the lightmap. Defaults to true.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Gets or sets whether box occluders cast shadows from this light. Defaults to true.</summary>
    public bool CastShadows { get; set; } = true;
}
