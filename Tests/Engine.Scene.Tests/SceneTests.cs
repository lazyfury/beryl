namespace Engine.Scene.Tests;

public class SceneTests
{
    [Fact]
    public void CreateEntity_TracksEntitiesInCreationOrder()
    {
        var scene = new Scene();

        var first = scene.CreateEntity("First");
        var second = scene.CreateEntity("Second");

        Assert.Equal(2, scene.EntityCount);
        Assert.Equal([first, second], scene.Entities);
        Assert.Equal("Scene", scene.Name);
    }

    [Fact]
    public void CreateEntity_UsesDeterministicDefaultNames()
    {
        var scene = new Scene();

        var first = scene.CreateEntity();
        var second = scene.CreateEntity("   ");

        Assert.Equal("Entity 1", first.Name);
        Assert.Equal("Entity 2", second.Name);
    }

    [Fact]
    public void DestroyEntity_RemovesEntityAndDetachesComponents()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();
        var component = entity.AddComponent<TestComponent>();

        Assert.True(scene.DestroyEntity(entity));

        Assert.True(entity.IsDestroyed);
        Assert.Equal(0, scene.EntityCount);
        Assert.Empty(scene.Entities);
        Assert.False(component.IsAttached);
        Assert.Null(component.Entity);
        Assert.Equal(1, component.DetachCount);
        Assert.False(scene.DestroyEntity(entity));
    }

    [Fact]
    public void DestroyEntity_RejectsEntityFromAnotherScene()
    {
        var first = new Scene("First");
        var second = new Scene("Second");
        var foreign = second.CreateEntity();

        Assert.Throws<InvalidOperationException>(() => first.DestroyEntity(foreign));
        Assert.Equal(1, second.EntityCount);
        Assert.False(foreign.IsDestroyed);
    }

    [Fact]
    public void DestroyEntity_DestroysDescendantsRecursively()
    {
        var scene = new Scene();
        var root = scene.CreateEntity("Root");
        var child = scene.CreateEntity("Child");
        var grandChild = scene.CreateEntity("GrandChild");

        child.Transform.SetParent(root.Transform);
        grandChild.Transform.SetParent(child.Transform);

        Assert.True(scene.DestroyEntity(root));

        Assert.Equal(0, scene.EntityCount);
        Assert.True(root.IsDestroyed);
        Assert.True(child.IsDestroyed);
        Assert.True(grandChild.IsDestroyed);
        Assert.Empty(root.Transform.Children);
        Assert.Empty(child.Transform.Children);
    }

    [Fact]
    public void DestroyEntity_ChildOnly_KeepsParentAlive()
    {
        var scene = new Scene();
        var parent = scene.CreateEntity("Parent");
        var childA = scene.CreateEntity("ChildA");
        var childB = scene.CreateEntity("ChildB");

        childA.Transform.SetParent(parent.Transform);
        childB.Transform.SetParent(parent.Transform);

        Assert.True(scene.DestroyEntity(childA));

        Assert.False(parent.IsDestroyed);
        Assert.False(childB.IsDestroyed);
        Assert.Equal(2, scene.EntityCount);
        Assert.Equal(1, parent.Transform.ChildCount);
        Assert.Same(childB.Transform, parent.Transform.Children[0]);
    }

    [Fact]
    public void DestroyEntity_DetachesComponentsInReverseAttachmentOrder()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();
        var log = new List<string>();

        entity.AddComponent(new RecordingComponent(log, "A"));
        entity.AddComponent(new RecordingComponent(log, "B"));

        scene.DestroyEntity(entity);

        Assert.Equal(new[] { "B", "A" }, log);
    }

    [Fact]
    public void Clear_DestroysAllEntities_AndDoesNotReuseIds()
    {
        var scene = new Scene();
        var first = scene.CreateEntity();
        var second = scene.CreateEntity();
        var component = first.AddComponent<TestComponent>();

        scene.Clear();

        Assert.Equal(0, scene.EntityCount);
        Assert.True(first.IsDestroyed);
        Assert.True(second.IsDestroyed);
        Assert.Equal(1, component.DetachCount);

        var third = scene.CreateEntity();
        Assert.Equal(3, third.Id);
    }

    [Fact]
    public void Collections_AreReadOnlyViews()
    {
        var scene = new Scene();
        var parent = scene.CreateEntity("Parent");
        var child = scene.CreateEntity("Child");
        child.Transform.SetParent(parent.Transform);

        Assert.Throws<NotSupportedException>(() => ((IList<Entity>)scene.Entities).Add(child));
        Assert.Throws<NotSupportedException>(() => ((IList<Component>)parent.Components).Add(child.Transform));
        Assert.Throws<NotSupportedException>(() => ((IList<Transform>)parent.Transform.Children).Add(child.Transform));
        Assert.Equal(1, parent.Transform.ChildCount);
        Assert.Equal(2, scene.EntityCount);
    }

    [Fact]
    public void AddComponent_AttachHookThrows_RollsBackAttachment()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();
        var component = new ThrowingAttachComponent();

        Assert.Throws<InvalidOperationException>(() => entity.AddComponent(component));

        Assert.Null(component.Entity);
        Assert.False(component.IsAttached);
        Assert.Single(entity.Components);
    }

    [Fact]
    public void RemoveComponent_DetachHookThrows_StillDetaches()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();
        var component = entity.AddComponent<ThrowingDetachComponent>();

        Assert.Throws<InvalidOperationException>(() => entity.RemoveComponent(component));

        Assert.Null(component.Entity);
        Assert.False(component.IsAttached);
        Assert.Single(entity.Components);
    }

    private sealed class TestComponent : Component
    {
        public int DetachCount { get; private set; }

        protected override void OnDetach() => DetachCount++;
    }

    private sealed class RecordingComponent(List<string> log, string name) : Component
    {
        protected override void OnDetach() => log.Add(name);
    }

    private sealed class ThrowingAttachComponent : Component
    {
        protected override void OnAttach() => throw new InvalidOperationException("attach failed");
    }

    private sealed class ThrowingDetachComponent : Component
    {
        protected override void OnDetach() => throw new InvalidOperationException("detach failed");
    }
}
