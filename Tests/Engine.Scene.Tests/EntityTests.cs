namespace Engine.Scene.Tests;

public class EntityTests
{
    [Fact]
    public void CreateEntity_AssignsIdentityNameAndTransform()
    {
        var scene = new Scene("Test");

        var first = scene.CreateEntity();
        var second = scene.CreateEntity("Custom");

        Assert.Equal(1, first.Id);
        Assert.Equal(2, second.Id);
        Assert.Equal("Entity 1", first.Name);
        Assert.Equal("Custom", second.Name);
        Assert.Same(scene, first.Scene);
        Assert.False(first.IsDestroyed);
        Assert.Same(first, first.Transform.Entity);
        Assert.Contains(first.Transform, first.Components);
    }

    [Fact]
    public void AddComponent_AttachesAndInvokesOnAttach()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();
        var component = new TestComponent();

        var result = entity.AddComponent(component);

        Assert.Same(component, result);
        Assert.Same(entity, component.Entity);
        Assert.True(component.IsAttached);
        Assert.Equal(1, component.AttachCount);
        Assert.Contains(component, entity.Components);
        Assert.Same(component, entity.GetComponent<TestComponent>());
        Assert.True(entity.HasComponent<TestComponent>());
        Assert.True(entity.TryGetComponent<TestComponent>(out var found));
        Assert.Same(component, found);
    }

    [Fact]
    public void AddComponent_GenericOverload_CreatesInstance()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();

        var component = entity.AddComponent<TestComponent>();

        Assert.Same(entity, component.Entity);
        Assert.True(component.IsAttached);
        Assert.Equal(1, component.AttachCount);
    }

    [Fact]
    public void AddComponent_RejectsAlreadyAttachedComponent()
    {
        var scene = new Scene();
        var first = scene.CreateEntity("First");
        var second = scene.CreateEntity("Second");
        var component = first.AddComponent<TestComponent>();

        Assert.Throws<InvalidOperationException>(() => second.AddComponent(component));
        Assert.Same(first, component.Entity);
    }

    [Fact]
    public void GetComponent_ReturnsNullWhenMissing()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();

        Assert.Null(entity.GetComponent<TestComponent>());
        Assert.False(entity.HasComponent<TestComponent>());
        Assert.False(entity.TryGetComponent<TestComponent>(out var found));
        Assert.Null(found);
    }

    [Fact]
    public void RemoveComponent_DetachesAndInvokesOnDetach()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();
        var component = entity.AddComponent<TestComponent>();

        Assert.True(entity.RemoveComponent(component));

        Assert.False(component.IsAttached);
        Assert.Null(component.Entity);
        Assert.Equal(1, component.DetachCount);
        Assert.DoesNotContain(component, entity.Components);
        Assert.False(entity.RemoveComponent(component));
    }

    [Fact]
    public void RemoveComponent_GenericOverload_RemovesFirstMatch()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();
        var component = entity.AddComponent<TestComponent>();

        Assert.True(entity.RemoveComponent<TestComponent>());
        Assert.False(component.IsAttached);
        Assert.False(entity.RemoveComponent<TestComponent>());
    }

    [Fact]
    public void DestroyedEntity_RejectsComponentChanges()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity();
        var component = entity.AddComponent<TestComponent>();

        scene.DestroyEntity(entity);

        Assert.True(entity.IsDestroyed);
        Assert.Equal(1, component.DetachCount);
        Assert.Throws<InvalidOperationException>(() => entity.AddComponent<TestComponent>());
        Assert.Throws<InvalidOperationException>(() => entity.RemoveComponent(component));
    }

    private sealed class TestComponent : Component
    {
        public int AttachCount { get; private set; }

        public int DetachCount { get; private set; }

        protected override void OnAttach() => AttachCount++;

        protected override void OnDetach() => DetachCount++;
    }
}
