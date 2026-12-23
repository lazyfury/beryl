namespace Engine.Scene.Tests;

public class TransformTests
{
    [Fact]
    public void NewTransform_HasIdentityDefaults()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity("Root");

        var transform = entity.Transform;

        Assert.Same(entity, transform.Entity);
        Assert.Null(transform.Parent);
        Assert.True(transform.IsRoot);
        Assert.Equal(0, transform.ChildCount);
        Assert.Empty(transform.Children);
        Assert.Equal(System.Numerics.Vector3.Zero, transform.LocalPosition);
        Assert.Equal(System.Numerics.Quaternion.Identity, transform.LocalRotation);
        Assert.Equal(System.Numerics.Vector3.One, transform.LocalScale);
        Assert.Equal(System.Numerics.Matrix4x4.Identity, transform.LocalMatrix);
        Assert.Equal(System.Numerics.Matrix4x4.Identity, transform.WorldMatrix);
    }

    [Fact]
    public void LocalMatrix_ComposesScaleRotationAndTranslation()
    {
        var scene = new Scene();

        var translated = scene.CreateEntity().Transform;
        translated.LocalPosition = new System.Numerics.Vector3(1f, 2f, 3f);
        translated.LocalScale = new System.Numerics.Vector3(2f, 2f, 2f);

        var scaledPoint = System.Numerics.Vector3.Transform(new System.Numerics.Vector3(1f, 0f, 0f), translated.LocalMatrix);
        AssertNearlyEqual(new System.Numerics.Vector3(3f, 2f, 3f), scaledPoint);

        var rotated = scene.CreateEntity().Transform;
        rotated.LocalRotation = System.Numerics.Quaternion.CreateFromAxisAngle(
            System.Numerics.Vector3.UnitZ,
            MathF.PI / 2f);

        var rotatedPoint = System.Numerics.Vector3.Transform(new System.Numerics.Vector3(1f, 0f, 0f), rotated.LocalMatrix);
        AssertNearlyEqual(new System.Numerics.Vector3(0f, 1f, 0f), rotatedPoint);
    }

    [Fact]
    public void WorldMatrix_CombinesParentAndChildTransforms()
    {
        var scene = new Scene();
        var parent = scene.CreateEntity("Parent");
        var child = scene.CreateEntity("Child");

        parent.Transform.LocalPosition = new System.Numerics.Vector3(10f, 0f, 0f);
        parent.Transform.LocalScale = new System.Numerics.Vector3(2f, 2f, 2f);
        child.Transform.LocalPosition = new System.Numerics.Vector3(1f, 0f, 0f);

        child.Transform.SetParent(parent.Transform);

        var worldPosition = System.Numerics.Vector3.Transform(System.Numerics.Vector3.Zero, child.Transform.WorldMatrix);
        AssertNearlyEqual(new System.Numerics.Vector3(12f, 0f, 0f), worldPosition);
    }

    [Fact]
    public void WorldMatrix_CacheRefreshesAfterLocalParentAndHierarchyChanges()
    {
        var scene = new Scene();
        var parent = scene.CreateEntity("Parent").Transform;
        var child = scene.CreateEntity("Child").Transform;
        var grandchild = scene.CreateEntity("Grandchild").Transform;
        child.SetParent(parent);
        grandchild.SetParent(child);
        parent.LocalPosition = new System.Numerics.Vector3(10f, 0f, 0f);
        child.LocalPosition = new System.Numerics.Vector3(1f, 0f, 0f);
        grandchild.LocalPosition = new System.Numerics.Vector3(0f, 1f, 0f);

        var initial = grandchild.WorldMatrix;
        AssertNearlyEqual(new System.Numerics.Vector3(11f, 1f, 0f), System.Numerics.Vector3.Transform(System.Numerics.Vector3.Zero, initial));

        // Reading repeatedly returns the same cached world matrix.
        Assert.Equal(initial, grandchild.WorldMatrix);

        // Local change refreshes this transform and descendants.
        grandchild.LocalPosition = new System.Numerics.Vector3(2f, 3f, 0f);
        AssertNearlyEqual(
            new System.Numerics.Vector3(13f, 3f, 0f),
            System.Numerics.Vector3.Transform(System.Numerics.Vector3.Zero, grandchild.WorldMatrix));

        // Ancestor change invalidates cached child matrices.
        parent.LocalPosition = new System.Numerics.Vector3(20f, 0f, 0f);
        AssertNearlyEqual(
            new System.Numerics.Vector3(23f, 3f, 0f),
            System.Numerics.Vector3.Transform(System.Numerics.Vector3.Zero, grandchild.WorldMatrix));

        // Rotation and scale changes are reflected in cached matrices.
        parent.LocalRotation = System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitZ, MathF.PI / 2f);
        parent.LocalScale = new System.Numerics.Vector3(2f, 2f, 2f);
        AssertNearlyEqual(
            new System.Numerics.Vector3(14f, 6f, 0f),
            System.Numerics.Vector3.Transform(System.Numerics.Vector3.Zero, grandchild.WorldMatrix));

        // Reparenting invalidates the moved subtree.
        var other = scene.CreateEntity("Other").Transform;
        grandchild.SetParent(other);
        AssertNearlyEqual(
            new System.Numerics.Vector3(2f, 3f, 0f),
            System.Numerics.Vector3.Transform(System.Numerics.Vector3.Zero, grandchild.WorldMatrix));

        // Reassigning the same local value is harmless and keeps the world transform.
        grandchild.LocalPosition = new System.Numerics.Vector3(2f, 3f, 0f);
        AssertNearlyEqual(
            new System.Numerics.Vector3(2f, 3f, 0f),
            System.Numerics.Vector3.Transform(System.Numerics.Vector3.Zero, grandchild.WorldMatrix));
    }

    [Fact]
    public void SetParent_UpdatesHierarchyLinks()
    {
        var scene = new Scene();
        var a = scene.CreateEntity("A").Transform;
        var b = scene.CreateEntity("B").Transform;
        var c = scene.CreateEntity("C").Transform;

        a.SetParent(b);

        Assert.Same(b, a.Parent);
        Assert.Contains(a, b.Children);
        Assert.Equal(1, b.ChildCount);
        Assert.False(a.IsRoot);

        a.SetParent(c);

        Assert.Same(c, a.Parent);
        Assert.Empty(b.Children);
        Assert.Contains(a, c.Children);

        a.SetParent(null);

        Assert.Null(a.Parent);
        Assert.Empty(c.Children);
        Assert.True(a.IsRoot);
    }

    [Fact]
    public void SetParent_RejectsSelfAndCycles()
    {
        var scene = new Scene();
        var a = scene.CreateEntity("A").Transform;
        var b = scene.CreateEntity("B").Transform;
        var c = scene.CreateEntity("C").Transform;

        Assert.Throws<InvalidOperationException>(() => a.SetParent(a));

        b.SetParent(a);
        c.SetParent(b);

        Assert.Throws<InvalidOperationException>(() => a.SetParent(b));
        Assert.Throws<InvalidOperationException>(() => a.SetParent(c));

        Assert.Null(a.Parent);
        Assert.Same(a, b.Parent);
        Assert.Same(b, c.Parent);
    }

    [Fact]
    public void SetParent_RejectsTransformsFromDifferentScenes()
    {
        var firstScene = new Scene("First");
        var secondScene = new Scene("Second");
        var child = firstScene.CreateEntity("Child").Transform;
        var otherParent = secondScene.CreateEntity("Parent").Transform;

        Assert.Throws<InvalidOperationException>(() => child.SetParent(otherParent));
        Assert.Null(child.Parent);
    }

    [Fact]
    public void SetParent_RejectsDestroyedEntities()
    {
        var scene = new Scene();
        var destroyed = scene.CreateEntity("Destroyed");
        var alive = scene.CreateEntity("Alive");

        scene.DestroyEntity(destroyed);

        Assert.Throws<InvalidOperationException>(() => alive.Transform.SetParent(destroyed.Transform));
        Assert.Throws<InvalidOperationException>(() => scene.CreateEntity("Another").Transform.SetParent(destroyed.Transform));
    }

    [Fact]
    public void Transform_CannotBeAddedOrRemovedAsComponent()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();

        Assert.Throws<InvalidOperationException>(() => entity.AddComponent(new Transform()));
        Assert.Throws<InvalidOperationException>(() => entity.RemoveComponent(entity.Transform));
        Assert.Same(entity.Transform, entity.GetComponent<Transform>());
    }

    private static void AssertNearlyEqual(System.Numerics.Vector3 expected, System.Numerics.Vector3 actual, float tolerance = 1e-5f)
    {
        Assert.InRange(MathF.Abs(expected.X - actual.X), 0f, tolerance);
        Assert.InRange(MathF.Abs(expected.Y - actual.Y), 0f, tolerance);
        Assert.InRange(MathF.Abs(expected.Z - actual.Z), 0f, tolerance);
    }
}
