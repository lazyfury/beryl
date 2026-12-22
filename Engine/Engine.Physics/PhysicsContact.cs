using Engine.Scene;

namespace Engine.Physics;

/// <summary>
/// Contact notification raised by <see cref="PhysicsSystem"/> after a step. One event is reported per
/// fixture pair (entities with multiple colliders may appear in multiple events).
/// </summary>
/// <param name="EntityA">First entity in the contact (order matches the backend fixture order).</param>
/// <param name="EntityB">Second entity in the contact.</param>
/// <param name="IsTrigger">True when either collider is a sensor (overlap-only/trigger contact).</param>
public sealed record PhysicsContact(Entity EntityA, Entity EntityB, bool IsTrigger);
