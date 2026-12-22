using System.Numerics;

namespace Engine.Physics.Tests;

public class PhysicsComponentTests
{
    [Fact]
    public void Rigidbody2D_HasExpectedDefaults()
    {
        var rigidbody = new Rigidbody2D();

        Assert.Equal(BodyType.Dynamic, rigidbody.Type);
        Assert.Equal(Vector2.Zero, rigidbody.LinearVelocity);
        Assert.Equal(0f, rigidbody.AngularVelocity);
        Assert.Equal(0f, rigidbody.LinearDamping);
        Assert.Equal(0f, rigidbody.AngularDamping);
        Assert.Equal(1f, rigidbody.GravityScale);
        Assert.False(rigidbody.FixedRotation);
        Assert.False(rigidbody.IsBullet);
    }

    [Fact]
    public void Rigidbody2D_AcceptsValidValues()
    {
        var rigidbody = new Rigidbody2D
        {
            Type = BodyType.Kinematic,
            LinearVelocity = new Vector2(1.5f, -2.5f),
            AngularVelocity = 3f,
            LinearDamping = 0.25f,
            AngularDamping = 0.5f,
            GravityScale = -1f,
            FixedRotation = true,
            IsBullet = true,
        };

        Assert.Equal(BodyType.Kinematic, rigidbody.Type);
        Assert.Equal(new Vector2(1.5f, -2.5f), rigidbody.LinearVelocity);
        Assert.Equal(3f, rigidbody.AngularVelocity);
        Assert.Equal(0.25f, rigidbody.LinearDamping);
        Assert.Equal(0.5f, rigidbody.AngularDamping);
        Assert.Equal(-1f, rigidbody.GravityScale);
        Assert.True(rigidbody.FixedRotation);
        Assert.True(rigidbody.IsBullet);
    }

    [Fact]
    public void Rigidbody2D_InvalidValues_Throw()
    {
        var rigidbody = new Rigidbody2D();

        Assert.Throws<ArgumentOutOfRangeException>(() => rigidbody.Type = (BodyType)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => rigidbody.LinearVelocity = new Vector2(float.NaN, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => rigidbody.LinearVelocity = new Vector2(0f, float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => rigidbody.AngularVelocity = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => rigidbody.LinearDamping = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => rigidbody.LinearDamping = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => rigidbody.AngularDamping = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => rigidbody.GravityScale = float.PositiveInfinity);
    }

    [Fact]
    public void BoxCollider2D_HasExpectedDefaults()
    {
        var box = new BoxCollider2D();

        Assert.Equal(Vector2.One, box.Size);
        Assert.Equal(Vector2.Zero, box.Offset);
        Assert.Equal(1f, box.Density);
        Assert.Equal(0.5f, box.Friction);
        Assert.Equal(0f, box.Restitution);
        Assert.False(box.IsSensor);
    }

    [Fact]
    public void BoxCollider2D_InvalidValues_Throw()
    {
        var box = new BoxCollider2D();

        Assert.Throws<ArgumentOutOfRangeException>(() => box.Size = new Vector2(0f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Size = new Vector2(1f, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Size = new Vector2(float.NaN, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Offset = new Vector2(float.PositiveInfinity, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Density = -1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Friction = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Restitution = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Restitution = 1.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => box.Restitution = float.NaN);
    }

    [Fact]
    public void CircleCollider2D_HasExpectedDefaults_AndValidates()
    {
        var circle = new CircleCollider2D();

        Assert.Equal(0.5f, circle.Radius);
        Assert.Equal(Vector2.Zero, circle.Offset);
        Assert.Equal(1f, circle.Density);
        Assert.Equal(0.5f, circle.Friction);
        Assert.Equal(0f, circle.Restitution);
        Assert.False(circle.IsSensor);

        circle.Radius = 2f;
        circle.Offset = new Vector2(1f, -1f);
        circle.Density = 0f;
        circle.Friction = 0f;
        circle.Restitution = 1f;
        circle.IsSensor = true;

        Assert.Equal(2f, circle.Radius);
        Assert.Equal(new Vector2(1f, -1f), circle.Offset);
        Assert.Equal(0f, circle.Density);
        Assert.Equal(0f, circle.Friction);
        Assert.Equal(1f, circle.Restitution);
        Assert.True(circle.IsSensor);

        Assert.Throws<ArgumentOutOfRangeException>(() => circle.Radius = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => circle.Radius = -1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => circle.Radius = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => circle.Offset = new Vector2(0f, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => circle.Density = -1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => circle.Friction = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => circle.Restitution = 2f);
    }
}
