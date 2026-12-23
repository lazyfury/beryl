using System.Numerics;
using AetherBody = nkast.Aether.Physics2D.Dynamics.Body;
using AetherBodyType = nkast.Aether.Physics2D.Dynamics.BodyType;
using AetherFixture = nkast.Aether.Physics2D.Dynamics.Fixture;
using AetherVector2 = nkast.Aether.Physics2D.Common.Vector2;
using AetherWorld = nkast.Aether.Physics2D.Dynamics.World;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Physics;

/// <summary>
/// Steps 2D rigid-body simulation for entities in a <see cref="Scene"/> using a wrapped
/// <c>Aether.Physics2D</c> backend (implementation detail; public APIs expose only engine and
/// System.Numerics types). Call <see cref="Step"/> once per fixed update with the fixed timestep.
/// Single-threaded; entities are expected at the scene root (physics uses Transform XY position and
/// Z rotation; parent transforms and scale are not propagated).
/// </summary>
public sealed class PhysicsSystem : IDisposable
{
    private readonly Dictionary<SceneType, SceneState> _scenes = [];
    private Vector2 _gravity = new(0f, -9.81f);
    private bool _disposed;

    /// <summary>
    /// Raised after <see cref="Step"/> for each fixture pair whose collision/touch began during that step.
    /// Subscribers run on the stepping thread after the solver is unlocked and may safely modify entities.
    /// </summary>
    public event Action<PhysicsContact>? ContactBegun;

    /// <summary>
    /// Raised after <see cref="Step"/> for each fixture pair whose collision/touch ended during that step.
    /// Subscribers run on the stepping thread after the solver is unlocked and may safely modify entities.
    /// </summary>
    public event Action<PhysicsContact>? ContactEnded;

    /// <summary>
    /// Gets or sets world gravity in world units per second squared. Defaults to <c>(0, -9.81)</c>.
    /// Applied to dynamic bodies scaled by each body's <see cref="Rigidbody2D.GravityScale"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is not finite.</exception>
    public Vector2 Gravity
    {
        get => _gravity;
        set
        {
            PhysicsValidation.Finite(value, nameof(value));
            _gravity = value;
        }
    }

    /// <summary>
    /// Advances physics by <paramref name="fixedDeltaSeconds"/> for all entities in
    /// <paramref name="scene"/>: creates bodies/fixtures on first encounter, removes bodies for
    /// destroyed/removed entities, synchronizes component/Transform state into the simulation,
    /// steps the solver, and writes positions, rotations, and velocities back.
    /// </summary>
    /// <param name="scene">Scene whose physics entities are simulated.</param>
    /// <param name="fixedDeltaSeconds">Fixed timestep in seconds; must be finite and greater than zero.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the system has been disposed.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scene"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="fixedDeltaSeconds"/> is not finite or not positive.</exception>
    public void Step(SceneType scene, float fixedDeltaSeconds)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(scene);

        if (!float.IsFinite(fixedDeltaSeconds) || fixedDeltaSeconds <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(fixedDeltaSeconds),
                fixedDeltaSeconds,
                "Fixed delta must be finite and greater than zero.");
        }

        if (!_scenes.TryGetValue(scene, out var state))
        {
            state = new SceneState();
            _scenes[scene] = state;
        }

        RemoveStaleBodies(scene, state);
        EnsureBodiesAndSync(scene, state);
        ApplyGravity(state);

        state.BegunContacts.Clear();
        state.EndedContacts.Clear();
        state.BegunPairs.Clear();
        state.EndedPairs.Clear();

        state.World.Step(fixedDeltaSeconds);
        state.World.ClearForces();

        SyncFromBodies(state);
        DispatchContacts(state);
    }

    /// <summary>Removes all tracked bodies for <paramref name="scene"/> from this system.</summary>
    /// <param name="scene">Scene whose physics state is cleared.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the system has been disposed.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scene"/> is <see langword="null"/>.</exception>
    public void Clear(SceneType scene)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(scene);

        if (_scenes.Remove(scene, out var state))
        {
            state.World.Clear();
        }
    }

    /// <summary>Clears all tracked scenes/worlds. Idempotent.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        foreach (var state in _scenes.Values)
        {
            state.World.Clear();
        }

        _scenes.Clear();
    }

    private static void RemoveStaleBodies(SceneType scene, SceneState state)
    {
        if (state.Bodies.Count == 0)
        {
            return;
        }

        List<Entity>? stale = null;

        foreach (var pair in state.Bodies)
        {
            var entity = pair.Key;

            if (entity.IsDestroyed || !entity.HasComponent<Rigidbody2D>() || !ReferenceEquals(entity.Scene, scene))
            {
                stale ??= [];
                stale.Add(entity);
            }
        }

        if (stale is null)
        {
            return;
        }

        foreach (var entity in stale)
        {
            state.World.Remove(state.Bodies[entity].Body);
            state.Bodies.Remove(entity);
        }
    }

    private static void EnsureBodiesAndSync(SceneType scene, SceneState state)
    {
        var entities = scene.Entities;

        for (var entityIndex = 0; entityIndex < entities.Count; entityIndex++)
        {
            var entity = entities[entityIndex];

            if (!entity.TryGetComponent<Rigidbody2D>(out var rigidbody) || rigidbody is null)
            {
                continue;
            }

            if (state.Bodies.TryGetValue(entity, out var entry) &&
                !ReferenceEquals(entry.Rigidbody, rigidbody))
            {
                state.World.Remove(entry.Body);
                state.Bodies.Remove(entity);
            }

            if (!state.Bodies.TryGetValue(entity, out entry))
            {
                var body = CreateBody(state, entity, rigidbody);
                entry = new BodyState(body, rigidbody);
                state.Bodies[entity] = entry;
            }

            SyncToBody(entity, entry.Rigidbody, entry.Body);
        }
    }

    private static AetherBody CreateBody(SceneState state, Entity entity, Rigidbody2D rigidbody)
    {
        var position = entity.Transform.LocalPosition;
        var body = state.World.CreateBody(
            new AetherVector2(position.X, position.Y),
            GetRotationZ(entity.Transform.LocalRotation),
            ToAether(rigidbody.Type));

        var components = entity.Components;

        for (var componentIndex = 0; componentIndex < components.Count; componentIndex++)
        {
            switch (components[componentIndex])
            {
                case BoxCollider2D box:
                    {
                        var fixture = body.CreateRectangle(
                            box.Size.X,
                            box.Size.Y,
                            box.Density,
                            ToAether(box.Offset));
                        ApplyFixture(state, fixture, entity, box.Friction, box.Restitution, box.IsSensor);
                        break;
                    }

                case CircleCollider2D circle:
                    {
                        var fixture = body.CreateCircle(
                            circle.Radius,
                            circle.Density,
                            ToAether(circle.Offset));
                        ApplyFixture(state, fixture, entity, circle.Friction, circle.Restitution, circle.IsSensor);
                        break;
                    }
            }
        }

        body.ResetMassData();
        return body;
    }

    private static void ApplyFixture(
        SceneState state,
        AetherFixture fixture,
        Entity entity,
        float friction,
        float restitution,
        bool isSensor)
    {
        fixture.Friction = friction;
        fixture.Restitution = restitution;
        fixture.IsSensor = isSensor;
        fixture.Tag = entity;
        fixture.OnCollision += (self, other, _) => HandleCollision(state, self, other);
        fixture.OnSeparation += (self, other, _) => HandleSeparation(state, self, other);
    }

    private static bool HandleCollision(SceneState state, AetherFixture self, AetherFixture other)
    {
        if (self.Tag is Entity entityA && other.Tag is Entity entityB &&
            TryAddUniquePair(state.BegunPairs, self, other))
        {
            // Aether invokes callbacks on both fixtures; keep one engine-level event per fixture pair per step.
            state.BegunContacts.Add(new PhysicsContact(entityA, entityB, self.IsSensor || other.IsSensor));
        }

        return true;
    }

    private static void HandleSeparation(SceneState state, AetherFixture self, AetherFixture other)
    {
        if (self.Tag is Entity entityA && other.Tag is Entity entityB &&
            TryAddUniquePair(state.EndedPairs, self, other))
        {
            state.EndedContacts.Add(new PhysicsContact(entityA, entityB, self.IsSensor || other.IsSensor));
        }
    }

    private static bool TryAddUniquePair(
        HashSet<(AetherFixture A, AetherFixture B)> pairs,
        AetherFixture self,
        AetherFixture other)
    {
        if (!pairs.Add((self, other)))
        {
            return false;
        }

        pairs.Add((other, self));
        return true;
    }

    private void DispatchContacts(SceneState state)
    {
        if (state.BegunContacts.Count > 0)
        {
            var begun = state.BegunContacts.ToArray();
            state.BegunContacts.Clear();

            foreach (var contact in begun)
            {
                ContactBegun?.Invoke(contact);
            }
        }

        if (state.EndedContacts.Count > 0)
        {
            var ended = state.EndedContacts.ToArray();
            state.EndedContacts.Clear();

            foreach (var contact in ended)
            {
                ContactEnded?.Invoke(contact);
            }
        }
    }

    private static void SyncToBody(Entity entity, Rigidbody2D rigidbody, AetherBody body)
    {
        var targetType = ToAether(rigidbody.Type);

        if (body.BodyType != targetType)
        {
            body.BodyType = targetType;
        }

        var position = entity.Transform.LocalPosition;
        var targetPosition = new Vector2(position.X, position.Y);
        var targetRotation = GetRotationZ(entity.Transform.LocalRotation);
        var bodyPosition = ToNumerics(body.Position);

        if ((bodyPosition - targetPosition).LengthSquared() > 1e-10f ||
            MathF.Abs(NormalizeAngle(body.Rotation - targetRotation)) > 1e-4f)
        {
            body.SetTransform(ToAether(targetPosition), targetRotation);
        }

        if (rigidbody.Type == BodyType.Static)
        {
            body.LinearVelocity = new AetherVector2(0f, 0f);
            body.AngularVelocity = 0f;
        }
        else
        {
            body.LinearVelocity = ToAether(rigidbody.LinearVelocity);
            body.AngularVelocity = rigidbody.AngularVelocity;
        }

        body.LinearDamping = rigidbody.LinearDamping;
        body.AngularDamping = rigidbody.AngularDamping;

        if (body.FixedRotation != rigidbody.FixedRotation)
        {
            body.FixedRotation = rigidbody.FixedRotation;
        }

        body.IsBullet = rigidbody.IsBullet;
    }

    private void ApplyGravity(SceneState state)
    {
        if (_gravity == Vector2.Zero)
        {
            return;
        }

        foreach (var pair in state.Bodies)
        {
            var rigidbody = pair.Value.Rigidbody;

            if (rigidbody.Type != BodyType.Dynamic || rigidbody.GravityScale == 0f)
            {
                continue;
            }

            var body = pair.Value.Body;
            var mass = body.Mass;

            if (mass <= 0f)
            {
                continue;
            }

            body.ApplyForce(ToAether(_gravity * (mass * rigidbody.GravityScale)));
        }
    }

    private static void SyncFromBodies(SceneState state)
    {
        foreach (var pair in state.Bodies)
        {
            var entity = pair.Key;
            var entry = pair.Value;
            var rigidbody = entry.Rigidbody;

            if (rigidbody.Type == BodyType.Static)
            {
                continue;
            }

            var body = entry.Body;
            var localPosition = entity.Transform.LocalPosition;
            var bodyPosition = body.Position;

            entity.Transform.LocalPosition = new Vector3(bodyPosition.X, bodyPosition.Y, localPosition.Z);
            entity.Transform.LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, body.Rotation);

            rigidbody.LinearVelocity = ToNumerics(body.LinearVelocity);
            rigidbody.AngularVelocity = body.AngularVelocity;
        }
    }

    private static AetherBodyType ToAether(BodyType type) => type switch
    {
        BodyType.Static => AetherBodyType.Static,
        BodyType.Dynamic => AetherBodyType.Dynamic,
        BodyType.Kinematic => AetherBodyType.Kinematic,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Undefined body type."),
    };

    private static AetherVector2 ToAether(Vector2 value) => new(value.X, value.Y);

    private static Vector2 ToNumerics(AetherVector2 value) => new(value.X, value.Y);

    internal static float GetRotationZ(Quaternion rotation)
    {
        // Yaw (Z-axis angle) extracted from the quaternion; root Z-rotation is what physics syncs.
        return MathF.Atan2(
            2f * ((rotation.W * rotation.Z) + (rotation.X * rotation.Y)),
            1f - (2f * ((rotation.Y * rotation.Y) + (rotation.Z * rotation.Z))));
    }

    private static float NormalizeAngle(float angle)
    {
        const float TwoPi = MathF.PI * 2f;

        angle %= TwoPi;

        if (angle > MathF.PI)
        {
            angle -= TwoPi;
        }
        else if (angle < -MathF.PI)
        {
            angle += TwoPi;
        }

        return angle;
    }

    private readonly record struct BodyState(AetherBody Body, Rigidbody2D Rigidbody);

    private sealed class SceneState
    {
        public SceneState()
        {
            // Gravity is applied per body as a force so GravityScale can be honored; the backend's
            // uniform world gravity stays disabled.
            World.Gravity = new AetherVector2(0f, 0f);
        }

        public AetherWorld World { get; } = new();

        public Dictionary<Entity, BodyState> Bodies { get; } = [];

        public List<PhysicsContact> BegunContacts { get; } = [];

        public List<PhysicsContact> EndedContacts { get; } = [];

        public HashSet<(AetherFixture, AetherFixture)> BegunPairs { get; } = [];

        public HashSet<(AetherFixture, AetherFixture)> EndedPairs { get; } = [];
    }
}
