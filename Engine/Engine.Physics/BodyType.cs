namespace Engine.Physics;

/// <summary>Simulation behavior of a <see cref="Rigidbody2D"/>.</summary>
public enum BodyType
{
    /// <summary>Immovable body with infinite mass; ignores gravity and collision response.</summary>
    Static,

    /// <summary>Fully simulated body affected by gravity, forces, and collision response.</summary>
    Dynamic,

    /// <summary>Body moved by its velocity only; infinite mass, not affected by gravity or collisions.</summary>
    Kinematic,
}
