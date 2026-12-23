using System.Numerics;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Physics.Tests;

public class PhysicsSystemTests
{
    private const float Dt = 1f / 60f;

    private static void Step(PhysicsSystem physics, SceneType scene, int steps)
    {
        for (var index = 0; index < steps; index++)
        {
            physics.Step(scene, Dt);
        }
    }

    private static Entity CreateDynamicBox(SceneType scene, Vector2 position, Vector2 size, float restitution = 0f)
    {
        var entity = scene.CreateEntity("DynamicBox");
        entity.Transform.LocalPosition = new Vector3(position.X, position.Y, 0f);
        entity.AddComponent<Rigidbody2D>();
        var box = entity.AddComponent<BoxCollider2D>();
        box.Size = size;
        box.Restitution = restitution;
        return entity;
    }

    private static Entity CreateStaticBox(SceneType scene, Vector2 position, Vector2 size, bool sensor = false)
    {
        var entity = scene.CreateEntity("StaticBox");
        entity.Transform.LocalPosition = new Vector3(position.X, position.Y, 0f);
        var rigidbody = entity.AddComponent<Rigidbody2D>();
        rigidbody.Type = BodyType.Static;
        var box = entity.AddComponent<BoxCollider2D>();
        box.Size = size;
        box.IsSensor = sensor;
        return entity;
    }

    [Fact]
    public void System_ArgumentValidation_AndGravityDefaults()
    {
        using var physics = new PhysicsSystem();

        Assert.Equal(new Vector2(0f, -9.81f), physics.Gravity);
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.Gravity = new Vector2(float.NaN, 0f));

        var scene = new SceneType();
        Assert.Throws<ArgumentNullException>(() => physics.Step(null!, Dt));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.Step(scene, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.Step(scene, -0.1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.Step(scene, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.Step(scene, float.PositiveInfinity));
        Assert.Throws<ArgumentNullException>(() => physics.Clear(null!));
    }

    [Fact]
    public void Dispose_IsIdempotent_AndRejectsFurtherSteps()
    {
        var physics = new PhysicsSystem();
        var scene = new SceneType();

        physics.Dispose();
        physics.Dispose();

        Assert.Throws<ObjectDisposedException>(() => physics.Step(scene, Dt));
        Assert.Throws<ObjectDisposedException>(() => physics.Clear(scene));
    }

    [Fact]
    public void DynamicBody_FallsUnderGravity_PreservingZ()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var entity = CreateDynamicBox(scene, new Vector2(0f, 10f), Vector2.One);
        entity.Transform.LocalPosition = new Vector3(0f, 10f, 3f);

        Step(physics, scene, 30);

        var position = entity.Transform.LocalPosition;
        var rigidbody = entity.GetComponent<Rigidbody2D>()!;
        // Semi-implicit Euler free fall over 0.5 s: y ≈ 10 - 0.5 * 9.81 * 0.25 ≈ 8.77.
        Assert.InRange(position.Y, 8.5f, 9.0f);
        Assert.Equal(0f, position.X, 4);
        Assert.Equal(3f, position.Z, 4);
        Assert.True(rigidbody.LinearVelocity.Y < -1f);
    }

    [Fact]
    public void GravityScaleZero_DisablesGravity_AndKeepsInitialVelocity()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var entity = CreateDynamicBox(scene, new Vector2(0f, 10f), Vector2.One);
        var rigidbody = entity.GetComponent<Rigidbody2D>()!;
        rigidbody.GravityScale = 0f;
        rigidbody.LinearVelocity = new Vector2(2f, 0f);

        Step(physics, scene, 30);

        var position = entity.Transform.LocalPosition;
        Assert.InRange(position.X, 0.9f, 1.1f);
        Assert.InRange(position.Y, 9.99f, 10.01f);
        Assert.InRange(rigidbody.LinearVelocity.X, 1.9f, 2.1f);
        Assert.InRange(rigidbody.LinearVelocity.Y, -0.01f, 0.01f);
    }

    [Fact]
    public void StaticBody_DoesNotMoveUnderGravityOrVelocity()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var entity = CreateStaticBox(scene, new Vector2(1f, 5f), Vector2.One);
        var rigidbody = entity.GetComponent<Rigidbody2D>()!;
        rigidbody.LinearVelocity = new Vector2(10f, 10f);

        Step(physics, scene, 60);

        Assert.Equal(1f, entity.Transform.LocalPosition.X, 4);
        Assert.Equal(5f, entity.Transform.LocalPosition.Y, 4);
    }

    [Fact]
    public void KinematicBody_MovesByVelocity_IgnoresGravityAndCollisions()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var entity = CreateDynamicBox(scene, new Vector2(0f, 0f), Vector2.One);
        var rigidbody = entity.GetComponent<Rigidbody2D>()!;
        rigidbody.Type = BodyType.Kinematic;
        rigidbody.LinearVelocity = new Vector2(2f, 0f);

        Step(physics, scene, 30);

        Assert.InRange(entity.Transform.LocalPosition.X, 0.9f, 1.1f);
        Assert.InRange(entity.Transform.LocalPosition.Y, -0.01f, 0.01f);
        Assert.InRange(rigidbody.LinearVelocity.X, 1.9f, 2.1f);
        Assert.InRange(rigidbody.LinearVelocity.Y, -0.01f, 0.01f);
    }

    [Fact]
    public void BoxOnStaticFloor_ComesToRestWithoutTunneling()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        CreateStaticBox(scene, new Vector2(0f, 0f), new Vector2(10f, 1f));
        var dynamic = CreateDynamicBox(scene, new Vector2(0f, 3f), new Vector2(1f, 1f));

        Step(physics, scene, 300);

        var position = dynamic.Transform.LocalPosition;
        Assert.InRange(position.Y, 0.8f, 1.3f);
        Assert.InRange(MathF.Abs(dynamic.GetComponent<Rigidbody2D>()!.LinearVelocity.Y), 0f, 0.5f);
        Assert.Equal(0f, position.X, 2);
    }

    [Fact]
    public void Restitution_CausesBounceOffStaticFloor()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        CreateStaticBox(scene, new Vector2(0f, 0f), new Vector2(10f, 1f));
        var entity = scene.CreateEntity("BouncyCircle");
        entity.Transform.LocalPosition = new Vector3(0f, 3f, 0f);
        entity.AddComponent<Rigidbody2D>();
        var circle = entity.AddComponent<CircleCollider2D>();
        circle.Radius = 0.5f;
        circle.Restitution = 0.8f;

        var bounced = false;

        for (var step = 0; step < 180; step++)
        {
            physics.Step(scene, Dt);

            if (step > 5 && entity.GetComponent<Rigidbody2D>()!.LinearVelocity.Y > 1f)
            {
                bounced = true;
                break;
            }
        }

        Assert.True(bounced, "Expected the dynamic circle to bounce upward off the floor.");
    }

    [Fact]
    public void CircleOnStaticCircle_RestsAboveContact()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();

        var ground = scene.CreateEntity("StaticCircle");
        ground.Transform.LocalPosition = new Vector3(0f, 0f, 0f);
        ground.AddComponent<Rigidbody2D>().Type = BodyType.Static;
        ground.AddComponent<CircleCollider2D>().Radius = 1f;

        var ball = scene.CreateEntity("DynamicCircle");
        ball.Transform.LocalPosition = new Vector3(0f, 3f, 0f);
        ball.AddComponent<Rigidbody2D>();
        ball.AddComponent<CircleCollider2D>().Radius = 0.5f;

        Step(physics, scene, 300);

        // Static circle radius 1 plus dynamic radius 0.5 = resting center at y ≈ 1.5.
        Assert.InRange(ball.Transform.LocalPosition.Y, 1.3f, 1.8f);
    }

    [Fact]
    public void MultipleCollidersOnOneEntity_AllParticipate()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        CreateStaticBox(scene, new Vector2(0f, 0f), new Vector2(10f, 1f));

        var entity = scene.CreateEntity("Compound");
        entity.Transform.LocalPosition = new Vector3(0f, 3f, 0f);
        entity.AddComponent<Rigidbody2D>();
        entity.AddComponent<BoxCollider2D>().Size = new Vector2(1f, 1f);
        var circle = entity.AddComponent<CircleCollider2D>();
        circle.Radius = 0.5f;
        circle.Offset = new Vector2(2f, 0f);

        Step(physics, scene, 300);

        Assert.InRange(entity.Transform.LocalPosition.Y, 0.8f, 1.3f);
    }

    [Fact]
    public void SensorFloor_DoesNotResolveCollision()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        CreateStaticBox(scene, new Vector2(0f, 0f), new Vector2(10f, 1f), sensor: true);
        var dynamic = CreateDynamicBox(scene, new Vector2(0f, 3f), new Vector2(1f, 1f));

        Step(physics, scene, 120);

        Assert.True(dynamic.Transform.LocalPosition.Y < 0f);
    }

    [Fact]
    public void Rotation_IsSynchronizedFromAngularVelocity_AndFixedRotationLocksIt()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var entity = CreateDynamicBox(scene, new Vector2(0f, 0f), new Vector2(1f, 1f));
        var rigidbody = entity.GetComponent<Rigidbody2D>()!;
        rigidbody.GravityScale = 0f;
        rigidbody.AngularVelocity = 2f;

        Step(physics, scene, 30);

        var rotatedX = Vector3.Transform(Vector3.UnitX, entity.Transform.LocalRotation);
        Assert.InRange(rotatedX.X, 0.48f, 0.60f); // cos(1.0)
        Assert.InRange(rotatedX.Y, 0.78f, 0.90f); // sin(1.0)
        Assert.InRange(rigidbody.AngularVelocity, 1.9f, 2.1f);

        rigidbody.FixedRotation = true;
        rigidbody.AngularVelocity = 5f;
        Step(physics, scene, 60);

        var afterLockX = Vector3.Transform(Vector3.UnitX, entity.Transform.LocalRotation);
        Assert.InRange(Vector3.Dot(rotatedX, afterLockX), 0.999f, 1.001f);
        Assert.InRange(rigidbody.AngularVelocity, -0.01f, 0.01f);
    }

    [Fact]
    public void TransformAndVelocity_SynchronizeBothWays()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var entity = CreateDynamicBox(scene, new Vector2(0f, 0f), new Vector2(1f, 1f));
        var rigidbody = entity.GetComponent<Rigidbody2D>()!;
        rigidbody.GravityScale = 0f;

        entity.Transform.LocalPosition = new Vector3(5f, 2f, 4f);
        physics.Step(scene, Dt);

        Assert.Equal(5f, entity.Transform.LocalPosition.X, 3);
        Assert.Equal(2f, entity.Transform.LocalPosition.Y, 3);
        Assert.Equal(4f, entity.Transform.LocalPosition.Z, 3);

        rigidbody.LinearVelocity = new Vector2(3f, 0f);
        physics.Step(scene, Dt);

        Assert.InRange(entity.Transform.LocalPosition.X, 5.04f, 5.06f);
        Assert.Equal(4f, entity.Transform.LocalPosition.Z, 3);
        Assert.InRange(rigidbody.LinearVelocity.X, 2.99f, 3.01f);
    }

    [Fact]
    public void DestroyedFloorEntity_IsRemovedFromSimulation()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var floor = CreateStaticBox(scene, new Vector2(0f, 0f), new Vector2(10f, 1f));
        var dynamic = CreateDynamicBox(scene, new Vector2(0f, 3f), new Vector2(1f, 1f));

        Step(physics, scene, 300);
        Assert.InRange(dynamic.Transform.LocalPosition.Y, 0.8f, 1.3f);

        scene.DestroyEntity(floor);
        Step(physics, scene, 60);

        Assert.True(dynamic.Transform.LocalPosition.Y < 0f);
    }

    [Fact]
    public void ColliderWithoutRigidbody_IsIgnored()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();

        var colliderOnly = scene.CreateEntity("ColliderOnly");
        colliderOnly.Transform.LocalPosition = new Vector3(0f, 0f, 0f);
        colliderOnly.AddComponent<BoxCollider2D>().Size = new Vector2(10f, 1f);

        var dynamic = CreateDynamicBox(scene, new Vector2(0f, 3f), new Vector2(1f, 1f));

        Step(physics, scene, 120);

        Assert.True(dynamic.Transform.LocalPosition.Y < 0f);
    }

    [Fact]
    public void RigidbodyWithoutCollider_StillFalls()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var entity = scene.CreateEntity("NoCollider");
        entity.Transform.LocalPosition = new Vector3(0f, 10f, 0f);
        entity.AddComponent<Rigidbody2D>();

        Step(physics, scene, 60);

        Assert.True(entity.Transform.LocalPosition.Y < 9.5f);
    }

    [Fact]
    public void Clear_RemovesTrackedBodies_AndNextStepResyncsFromTransform()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var entity = CreateDynamicBox(scene, new Vector2(0f, 10f), Vector2.One);

        physics.Step(scene, Dt);
        physics.Clear(scene);
        entity.Transform.LocalPosition = new Vector3(0f, 5f, 0f);
        physics.Step(scene, Dt);

        Assert.InRange(entity.Transform.LocalPosition.Y, 4.99f, 5.01f);
    }

    [Fact]
    public void ContactBegun_RaisesOnceWithEntitiesForFloorContact()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var floor = CreateStaticBox(scene, new Vector2(0f, 0f), new Vector2(10f, 1f));
        var dynamic = CreateDynamicBox(scene, new Vector2(0f, 1.6f), new Vector2(1f, 1f));
        var body = dynamic.GetComponent<Rigidbody2D>()!;
        body.GravityScale = 0f;
        body.LinearVelocity = new Vector2(0f, -4f);

        var begun = new List<PhysicsContact>();
        physics.ContactBegun += contact => begun.Add(contact);

        Step(physics, scene, 40);

        Assert.Single(begun);
        var contact = begun[0];
        Assert.False(contact.IsTrigger);
        Assert.Equal(
            new[] { floor, dynamic }.OrderBy(entity => entity.Id),
            new[] { contact.EntityA, contact.EntityB }.OrderBy(entity => entity.Id));
    }

    [Fact]
    public void ContactEvents_MarkSensorContactsAsTriggers()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        _ = CreateStaticBox(scene, new Vector2(0f, 0f), new Vector2(10f, 1f), sensor: true);
        var dynamic = CreateDynamicBox(scene, new Vector2(0f, 1.6f), new Vector2(1f, 1f));
        var body = dynamic.GetComponent<Rigidbody2D>()!;
        body.GravityScale = 0f;
        body.LinearVelocity = new Vector2(0f, -2f);

        var begun = new List<PhysicsContact>();
        physics.ContactBegun += contact => begun.Add(contact);

        Step(physics, scene, 60);

        Assert.NotEmpty(begun);
        Assert.All(begun, contact => Assert.True(contact.IsTrigger));
    }

    [Fact]
    public void ContactEnded_RaisesWhenBodiesSeparate()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        _ = CreateStaticBox(scene, new Vector2(0f, 0f), new Vector2(10f, 1f));
        var dynamic = CreateDynamicBox(scene, new Vector2(0f, 1.6f), new Vector2(1f, 1f));
        var body = dynamic.GetComponent<Rigidbody2D>()!;
        body.GravityScale = 0f;
        body.LinearVelocity = new Vector2(0f, -4f);

        var begun = 0;
        var ended = new List<PhysicsContact>();
        physics.ContactBegun += _ => begun++;
        physics.ContactEnded += contact => ended.Add(contact);

#pragma warning disable CA1508 // ContactBegun event handler mutates 'begun' while Step runs.
        for (var step = 0; step < 60 && begun == 0; step++)
        {
            physics.Step(scene, Dt);
        }
#pragma warning restore CA1508

        Assert.Equal(1, begun);
        Assert.Empty(ended);

        dynamic.Transform.LocalPosition = new Vector3(0f, 10f, 0f);
        physics.Step(scene, Dt);

        Assert.Single(ended);
        Assert.False(ended[0].IsTrigger);
    }

    [Fact]
    public void ContactHandler_CanModifySceneSafely()
    {
        using var physics = new PhysicsSystem();
        var scene = new SceneType();
        var floor = CreateStaticBox(scene, new Vector2(0f, 0f), new Vector2(10f, 1f));
        var dynamic = CreateDynamicBox(scene, new Vector2(0f, 1.6f), new Vector2(1f, 1f));
        var body = dynamic.GetComponent<Rigidbody2D>()!;
        body.GravityScale = 0f;
        body.LinearVelocity = new Vector2(0f, -4f);

        var destroyedInHandler = false;
        physics.ContactBegun += contact =>
        {
            var other = ReferenceEquals(contact.EntityA, floor) ? contact.EntityB : contact.EntityA;
            if (ReferenceEquals(other, dynamic) && !destroyedInHandler)
            {
                destroyedInHandler = scene.DestroyEntity(dynamic);
            }
        };

        Step(physics, scene, 60);

        Assert.True(destroyedInHandler);
        Assert.True(dynamic.IsDestroyed);

        // Next step must clean up the removed body and keep working.
        Step(physics, scene, 2);
        Assert.Equal(1, scene.EntityCount);
    }

    [Fact]
    public void IdenticalScenes_ProduceDeterministicResults()
    {
        using var firstPhysics = new PhysicsSystem();
        using var secondPhysics = new PhysicsSystem();

        static (SceneType Scene, Entity Dynamic) Build()
        {
            var scene = new SceneType();
            CreateStaticBox(scene, new Vector2(0f, 0f), new Vector2(10f, 1f));
            var entity = scene.CreateEntity("Circle");
            entity.Transform.LocalPosition = new Vector3(0.25f, 3f, 0f);
            entity.AddComponent<Rigidbody2D>().AngularVelocity = 1.5f;
            var circle = entity.AddComponent<CircleCollider2D>();
            circle.Radius = 0.5f;
            circle.Restitution = 0.4f;
            return (scene, entity);
        }

        var (firstScene, firstDynamic) = Build();
        var (secondScene, secondDynamic) = Build();

        Step(firstPhysics, firstScene, 120);
        Step(secondPhysics, secondScene, 120);

        Assert.Equal(firstDynamic.Transform.LocalPosition, secondDynamic.Transform.LocalPosition);
        Assert.Equal(firstDynamic.Transform.LocalRotation, secondDynamic.Transform.LocalRotation);
        Assert.Equal(
            firstDynamic.GetComponent<Rigidbody2D>()!.LinearVelocity,
            secondDynamic.GetComponent<Rigidbody2D>()!.LinearVelocity);
    }
}
