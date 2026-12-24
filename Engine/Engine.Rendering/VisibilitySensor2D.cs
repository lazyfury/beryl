using System.Collections.ObjectModel;
using System.Numerics;
using Engine.Scene;

namespace Engine.Rendering;

/// <summary>
/// Lightweight gameplay sensor for stealth vision cones and circular light triggers. Position comes
/// from the owning entity's world transform origin; every <see cref="VisibilitySensorSystem.Step"/>
/// scans live <see cref="VisibilityTarget2D"/> entities within <see cref="Radius"/> and the optional
/// <see cref="FieldOfViewDegrees"/> cone, optionally requiring unobstructed line of sight around
/// <see cref="BoxOccluder2D"/>/<see cref="PolygonOccluder2D"/> geometry.
/// </summary>
public sealed class VisibilitySensor2D : Component
{
    private readonly List<VisibilityDetection> _visibleTargets = [];
    private readonly ReadOnlyCollection<VisibilityDetection> _visibleTargetsView;
    private float _radius = 6f;
    private Vector2 _direction = Vector2.UnitX;
    private float _fieldOfViewDegrees = 360f;

    /// <summary>Creates a full-circle 6-unit sensor facing +X with line-of-sight checks enabled.</summary>
    public VisibilitySensor2D()
    {
        _visibleTargetsView = _visibleTargets.AsReadOnly();
    }

    /// <summary>Gets or sets whether this sensor scans targets. Defaults to true.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Gets or sets the detection radius in world units (finite, greater than zero). Defaults to 6.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or not positive.</exception>
    public float Radius
    {
        get => _radius;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Sensor radius must be finite and greater than zero.");
            }

            _radius = value;
        }
    }

    /// <summary>
    /// Gets or sets the normalized center direction of the field of view (finite, non-zero). Defaults to +X.
    /// Ignored when <see cref="FieldOfViewDegrees"/> is 360.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or is zero.</exception>
    public Vector2 Direction
    {
        get => _direction;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || value.LengthSquared() <= 1e-12f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Sensor direction must be finite and non-zero.");
            }

            _direction = Vector2.Normalize(value);
        }
    }

    /// <summary>
    /// Gets or sets the full field-of-view angle in degrees (finite, greater than zero and at most 360).
    /// A value of 360 is a full circle; smaller values form a cone centered on <see cref="Direction"/>.
    /// Defaults to 360.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or outside (0, 360].</exception>
    public float FieldOfViewDegrees
    {
        get => _fieldOfViewDegrees;
        set
        {
            if (!float.IsFinite(value) || value <= 0f || value > 360f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Field of view must be finite and in (0, 360] degrees.");
            }

            _fieldOfViewDegrees = value;
        }
    }

    /// <summary>Gets or sets whether occluders must be clear between the sensor and target sample points. Defaults to true.</summary>
    public bool RequireLineOfSight { get; set; } = true;

    /// <summary>
    /// Gets the targets detected during the most recent <see cref="VisibilitySensorSystem.Step"/> for
    /// this sensor. Cleared when the sensor is disabled, removed or destroyed.
    /// </summary>
    public IReadOnlyList<VisibilityDetection> VisibleTargets => _visibleTargetsView;

    internal void ClearVisibleTargets()
    {
        _visibleTargets.Clear();
    }

    internal void SetVisibleTargets(List<VisibilityDetection> detections)
    {
        _visibleTargets.Clear();

        for (var index = 0; index < detections.Count; index++)
        {
            _visibleTargets.Add(detections[index]);
        }
    }
}
