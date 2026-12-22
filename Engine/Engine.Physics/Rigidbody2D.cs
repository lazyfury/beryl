using System.Numerics;

namespace Engine.Physics;

/// <summary>
/// Component describing a 2D rigidbody simulated by <see cref="PhysicsSystem"/>. Holds settings and
/// state only; the system advances it on the fixed timestep. Requires at least one collider component
/// on the same entity to participate in collisions.
/// </summary>
public sealed class Rigidbody2D : Scene.Component
{
    private BodyType _type = BodyType.Dynamic;
    private Vector2 _linearVelocity = Vector2.Zero;
    private float _angularVelocity;
    private float _linearDamping;
    private float _angularDamping;
    private float _gravityScale = 1f;
    private bool _fixedRotation;
    private bool _isBullet;

    /// <summary>Gets or sets the simulation body type. Defaults to <see cref="BodyType.Dynamic"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not a defined <see cref="BodyType"/>.</exception>
    public BodyType Type
    {
        get => _type;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Undefined body type.");
            }

            _type = value;
        }
    }

    /// <summary>Gets or sets the linear velocity in world units per second (XY plane).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is not finite.</exception>
    public Vector2 LinearVelocity
    {
        get => _linearVelocity;
        set
        {
            PhysicsValidation.Finite(value, nameof(value));
            _linearVelocity = value;
        }
    }

    /// <summary>Gets or sets the angular velocity in radians per second around the Z axis.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite.</exception>
    public float AngularVelocity
    {
        get => _angularVelocity;
        set
        {
            PhysicsValidation.Finite(value, nameof(value));
            _angularVelocity = value;
        }
    }

    /// <summary>Gets or sets linear damping (non-negative). Defaults to 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or negative.</exception>
    public float LinearDamping
    {
        get => _linearDamping;
        set
        {
            PhysicsValidation.NonNegative(value, nameof(value));
            _linearDamping = value;
        }
    }

    /// <summary>Gets or sets angular damping (non-negative). Defaults to 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite or negative.</exception>
    public float AngularDamping
    {
        get => _angularDamping;
        set
        {
            PhysicsValidation.NonNegative(value, nameof(value));
            _angularDamping = value;
        }
    }

    /// <summary>
    /// Gets or sets the gravity multiplier applied to this body. Must be finite; defaults to 1.
    /// 0 disables gravity for the body; negative values invert it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite.</exception>
    public float GravityScale
    {
        get => _gravityScale;
        set
        {
            PhysicsValidation.Finite(value, nameof(value));
            _gravityScale = value;
        }
    }

    /// <summary>Gets or sets whether rotation is locked for this body. Defaults to false.</summary>
    public bool FixedRotation
    {
        get => _fixedRotation;
        set => _fixedRotation = value;
    }

    /// <summary>
    /// Gets or sets whether the body uses continuous collision detection (bullet). Defaults to false.
    /// </summary>
    public bool IsBullet
    {
        get => _isBullet;
        set => _isBullet = value;
    }
}
