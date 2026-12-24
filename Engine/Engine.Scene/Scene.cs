using System.Collections.ObjectModel;

namespace Engine.Scene;

/// <summary>
/// Owns entities and their components. A scene is a plain container: processing logic
/// (systems) is coordinated by the engine runtime, not by the scene itself.
/// </summary>
public sealed class Scene
{
    private readonly List<Entity> _entities = [];
    private readonly ReadOnlyCollection<Entity> _entitiesView;
    private int _nextEntityId = 1;

    /// <summary>Creates an empty scene.</summary>
    /// <param name="name">Display name of the scene.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is <see langword="null"/>.</exception>
    public Scene(string name = "Scene")
    {
        ArgumentNullException.ThrowIfNull(name);
        _entitiesView = _entities.AsReadOnly();
        Name = name;
    }

    /// <summary>Gets or sets the display name of the scene.</summary>
    public string Name { get; set; }

    /// <summary>
    /// Gets or sets whether simulation updates are paused for this scene. <see cref="SceneSystemScheduler"/>
    /// skips fixed/variable systems that do not opt into <see cref="SceneSystemHandle.RunWhenPaused"/>
    /// while paused; render-phase systems still run so paused UI can be drawn.
    /// </summary>
    public bool IsPaused { get; set; }

    /// <summary>Raised after a new entity has been added to this scene.</summary>
    public event Action<Entity>? EntityCreated;

    /// <summary>Raised after an entity has been removed from this scene and marked destroyed.</summary>
    public event Action<Entity>? EntityDestroyed;

    /// <summary>
    /// Raised after a non-<see cref="Transform"/> component has been attached to an entity in this scene.
    /// The required Transform is implicit and is covered by <see cref="EntityCreated"/>/<see cref="EntityDestroyed"/>.
    /// </summary>
    public event Action<Entity, Component>? ComponentAdded;

    /// <summary>
    /// Raised after a non-<see cref="Transform"/> component has been detached from an entity in this scene.
    /// </summary>
    public event Action<Entity, Component>? ComponentRemoved;

    /// <summary>Gets the live entities owned by this scene in creation order.</summary>
    public IReadOnlyList<Entity> Entities => _entitiesView;

    /// <summary>Gets the number of live entities in this scene.</summary>
    public int EntityCount => _entities.Count;

    /// <summary>Creates a new entity in this scene with a required transform.</summary>
    /// <param name="name">
    /// Optional display name. When null or whitespace, a deterministic name based on the entity id is used.
    /// </param>
    /// <returns>The created entity.</returns>
    public Entity CreateEntity(string? name = null)
    {
        var id = _nextEntityId++;
        var entityName = string.IsNullOrWhiteSpace(name) ? $"Entity {id}" : name;
        var entity = new Entity(this, id, entityName);
        _entities.Add(entity);
        EntityCreated?.Invoke(entity);
        return entity;
    }

    /// <summary>
    /// Destroys an entity and all of its descendants. Components are detached in reverse attachment
    /// order, the entity is removed from the scene, and further component operations on it are rejected.
    /// </summary>
    /// <param name="entity">The entity to destroy; must belong to this scene.</param>
    /// <returns><see langword="true"/> when the entity was destroyed; <see langword="false"/> when already destroyed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entity"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the entity belongs to a different scene.</exception>
    public bool DestroyEntity(Entity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        if (!ReferenceEquals(entity.Scene, this))
        {
            throw new InvalidOperationException("The entity does not belong to this scene.");
        }

        if (entity.IsDestroyed)
        {
            return false;
        }

        // Destroy descendants first so hierarchy links disappear bottom-up.
        var childTransforms = entity.Transform.Children;
        var children = new List<Entity>(entity.Transform.ChildCount);

        for (var index = 0; index < childTransforms.Count; index++)
        {
            if (childTransforms[index].Entity is { IsDestroyed: false } childEntity)
            {
                children.Add(childEntity);
            }
        }

        foreach (var child in children)
        {
            DestroyEntity(child);
        }

        entity.Transform.SetParent(null);
        entity.DetachAllComponents();
        _entities.Remove(entity);
        entity.IsDestroyed = true;
        EntityDestroyed?.Invoke(entity);
        return true;
    }

    /// <summary>Destroys all entities in the scene. Entity ids are not reused.</summary>
    public void Clear()
    {
        while (_entities.Count > 0)
        {
            DestroyEntity(_entities[^1]);
        }
    }

    internal void NotifyComponentAdded(Entity entity, Component component)
    {
        ComponentAdded?.Invoke(entity, component);
    }

    internal void NotifyComponentRemoved(Entity entity, Component component)
    {
        ComponentRemoved?.Invoke(entity, component);
    }
}
