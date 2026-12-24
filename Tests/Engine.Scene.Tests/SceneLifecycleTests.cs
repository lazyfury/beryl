namespace Engine.Scene.Tests;

public class SceneLifecycleTests
{
    [Fact]
    public void CreateEntity_RaisesEntityCreated_AfterEntityIsInScene()
    {
        var scene = new Scene();
        var events = new List<string>();
        Entity? created = null;

        scene.EntityCreated += entity =>
        {
            created = entity;
            events.Add($"created:{entity.Name}:count={scene.EntityCount}:contains={scene.Entities.Contains(entity)}");
        };

        var entity = scene.CreateEntity("Hero");

        Assert.Same(entity, created);
        Assert.Equal(new[] { "created:Hero:count=1:contains=True" }, events);
    }

    [Fact]
    public void AddAndRemoveComponent_RaiseEvents_AndExcludeImplicitTransform()
    {
        var scene = new Scene();
        var entity = scene.CreateEntity("Entity");
        var added = new List<Component>();
        var removed = new List<Component>();

        scene.ComponentAdded += (owner, component) =>
        {
            Assert.Same(entity, owner);
            added.Add(component);
        };
        scene.ComponentRemoved += (owner, component) =>
        {
            Assert.Same(entity, owner);
            removed.Add(component);
        };

        var first = entity.AddComponent<FirstTestComponent>();
        var second = entity.AddComponent<SecondTestComponent>();

        Assert.Equal(new Component[] { first, second }, added);
        Assert.Empty(removed);

        Assert.True(entity.RemoveComponent(first));
        Assert.Equal(new Component[] { first }, removed);
        Assert.Null(first.Entity);
        Assert.False(first.IsAttached);

        Assert.True(entity.RemoveComponent<SecondTestComponent>());
        Assert.Equal(new Component[] { first, second }, removed);
        Assert.DoesNotContain(entity.Transform, added);
        Assert.DoesNotContain(entity.Transform, removed);
    }

    [Fact]
    public void DestroyEntity_RaisesComponentRemovedThenEntityDestroyed_ForHierarchyBottomUp()
    {
        var scene = new Scene();
        var root = scene.CreateEntity("Root");
        var child = scene.CreateEntity("Child");
        child.Transform.SetParent(root.Transform);
        var rootFirst = root.AddComponent<FirstTestComponent>();
        var rootSecond = root.AddComponent<SecondTestComponent>();
        var childComponent = child.AddComponent<FirstTestComponent>();
        var events = new List<string>();

        scene.ComponentRemoved += (entity, component) =>
            events.Add($"removed:{entity.Name}:{component.GetType().Name}:attached={component.IsAttached}:destroyed={entity.IsDestroyed}");
        scene.EntityDestroyed += entity =>
            events.Add($"destroyed:{entity.Name}:count={scene.EntityCount}:destroyed={entity.IsDestroyed}");

        Assert.True(scene.DestroyEntity(root));

        Assert.Equal(0, scene.EntityCount);
        Assert.True(root.IsDestroyed);
        Assert.True(child.IsDestroyed);
        Assert.Equal(
            new[]
            {
                "removed:Child:FirstTestComponent:attached=False:destroyed=False",
                "destroyed:Child:count=1:destroyed=True",
                "removed:Root:SecondTestComponent:attached=False:destroyed=False",
                "removed:Root:FirstTestComponent:attached=False:destroyed=False",
                "destroyed:Root:count=0:destroyed=True",
            },
            events);
        Assert.Null(rootFirst.Entity);
        Assert.Null(rootSecond.Entity);
        Assert.Null(childComponent.Entity);
    }

    [Fact]
    public void Clear_DestroysEntitiesAndRaisesEvents()
    {
        var scene = new Scene();
        var destroyed = new List<string>();
        var created = new List<string>();

        scene.EntityCreated += entity => created.Add(entity.Name);
        scene.EntityDestroyed += entity => destroyed.Add(entity.Name);

        var first = scene.CreateEntity("First");
        var second = scene.CreateEntity("Second");

        Assert.Equal(new[] { "First", "Second" }, created);

        scene.Clear();

        Assert.Equal(0, scene.EntityCount);
        Assert.Equal(new[] { "Second", "First" }, destroyed);
        Assert.True(first.IsDestroyed);
        Assert.True(second.IsDestroyed);
    }

    private sealed class FirstTestComponent : Component
    {
    }

    private sealed class SecondTestComponent : Component
    {
    }
}
