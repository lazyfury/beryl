using System.Numerics;

namespace Engine.Physics;

/// <summary>
/// Axis-aligned box collider in world units, attached to an entity with a <see cref="Rigidbody2D"/>.
/// The box is centered on the body position plus <see cref="Offset"/>.
/// </summary>
public sealed class BoxCollider2D : Scene.Component
{
    private Vector2 _size = Vector2.One;
    private Vector2 _offset = Vector2.Zero;
    private float _density = 1f;
    private float _friction = 0.5f;
    private float _restitution;
    private bool _isSensor;

    /// <summary>Gets or sets the full box size in world units (both components positive). Defaults to 1×1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is not finite or not positive.</exception>
    public Vector2 Size
    {
        get => _size;
        set
        {
            PhysicsValidation.Positive(value, nameof(value));
            _size = value;
        }
    }

    /// <summary>Gets or sets the local center offset in world units. Defaults to zero.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is not finite.</exception>
    public Vector2 Offset
    {
        get => _offset;
        set
        {
            PhysicsValidation.Finite(value, nameof(value));
            _offset = value;
        }
    }

    /// <summary>Gets or sets the fixture density used to compute mass (non-negative). Defaults to 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or negative.</exception>
    public float Density
    {
        get => _density;
        set
        {
            PhysicsValidation.NonNegative(value, nameof(value));
            _density = value;
        }
    }

    /// <summary>Gets or sets the friction coefficient (non-negative). Defaults to 0.5.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or negative.</exception>
    public float Friction
    {
        get => _friction;
        set
        {
            PhysicsValidation.NonNegative(value, nameof(value));
            _friction = value;
        }
    }

    /// <summary>Gets or sets the restitution (bounciness) in [0, 1]. Defaults to 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or outside [0, 1].</exception>
    public float Restitution
    {
        get => _restitution;
        set
        {
            PhysicsValidation.UnitInterval(value, nameof(value));
            _restitution = value;
        }
    }

    /// <summary>Gets or sets whether the fixture is a sensor (detects overlap without response). Defaults to false.</summary>
    public bool IsSensor
    {
        get => _isSensor;
        set => _isSensor = value;
    }
}
