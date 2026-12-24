using System.Collections.ObjectModel;

namespace Engine.Scene;

/// <summary>
/// An identifiable object owned by a <see cref="Scene"/>. An entity has a stable identity, a name,
/// a required <see cref="Transform"/>, and an ordered list of attached components.
/// </summary>
public sealed class Entity
{
    private readonly List<Component> _components = [];
    private readonly ReadOnlyCollection<Component> _componentsView;

    internal Entity(Scene scene, int id, string name)
    {
        _componentsView = _components.AsReadOnly();
        Scene = scene;
        Id = id;
        Name = name;
        Transform = new Transform();
        Transform.Attach(this);
        _components.Add(Transform);
    }

    /// <summary>Gets the identity of this entity, unique within its scene.</summary>
    public int Id { get; }

    /// <summary>Gets or sets the display name of this entity.</summary>
    public string Name { get; set; }

    /// <summary>Gets the scene that owns this entity.</summary>
    public Scene Scene { get; }

    /// <summary>Gets the required transform component of this entity.</summary>
    public Transform Transform { get; }

    /// <summary>Gets whether this entity has been destroyed (removed from its scene).</summary>
    public bool IsDestroyed { get; internal set; }

    /// <summary>Gets all components attached to this entity, including the <see cref="Transform"/>.</summary>
    public IReadOnlyList<Component> Components => _componentsView;

    /// <summary>Creates and attaches a new component of type <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The component type; must have a public parameterless constructor.</typeparam>
    /// <returns>The attached component.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the entity is destroyed or when <typeparamref name="T"/> is <see cref="Transform"/>.
    /// </exception>
    public T AddComponent<T>()
        where T : Component, new()
    {
        return AddComponent(new T());
    }

    /// <summary>Attaches an existing component instance to this entity.</summary>
    /// <typeparam name="T">The component type.</typeparam>
    /// <param name="component">The component instance to attach.</param>
    /// <returns>The attached component.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="component"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the entity is destroyed, when the component is already attached to an entity,
    /// or when the component is a <see cref="Transform"/>.
    /// </exception>
    public T AddComponent<T>(T component)
        where T : Component
    {
        ArgumentNullException.ThrowIfNull(component);
        ThrowIfDestroyed();

        if (component is Transform)
        {
            throw new InvalidOperationException(
                "Transform is created by the entity and cannot be added as a component.");
        }

        if (component.IsAttached)
        {
            throw new InvalidOperationException("The component is already attached to an entity.");
        }

        _components.Add(component);

        try
        {
            component.Attach(this);
        }
        catch
        {
            _components.Remove(component);
            throw;
        }

        Scene.NotifyComponentAdded(this, component);
        return component;
    }

    /// <summary>Gets the first attached component of type <typeparamref name="T"/>, or <see langword="null"/>.</summary>
    /// <typeparam name="T">The component type to search for.</typeparam>
    public T? GetComponent<T>()
        where T : Component
    {
        foreach (var component in _components)
        {
            if (component is T match)
            {
                return match;
            }
        }

        return null;
    }

    /// <summary>Tries to get the first attached component of type <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The component type to search for.</typeparam>
    /// <param name="component">The component when found; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when a component was found.</returns>
    public bool TryGetComponent<T>(out T? component)
        where T : Component
    {
        component = GetComponent<T>();
        return component is not null;
    }

    /// <summary>Gets whether a component of type <typeparamref name="T"/> is attached.</summary>
    /// <typeparam name="T">The component type to check for.</typeparam>
    public bool HasComponent<T>()
        where T : Component
    {
        return GetComponent<T>() is not null;
    }

    /// <summary>Detaches and removes a component from this entity.</summary>
    /// <param name="component">The component to remove.</param>
    /// <returns><see langword="true"/> when the component was attached to this entity and removed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="component"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the entity is destroyed or when <paramref name="component"/> is the required <see cref="Transform"/>.
    /// </exception>
    public bool RemoveComponent(Component component)
    {
        ArgumentNullException.ThrowIfNull(component);
        ThrowIfDestroyed();

        if (ReferenceEquals(component, Transform))
        {
            throw new InvalidOperationException("The Transform component cannot be removed from an entity.");
        }

        if (!_components.Remove(component))
        {
            return false;
        }

        try
        {
            component.Detach();
        }
        finally
        {
            Scene.NotifyComponentRemoved(this, component);
        }

        return true;
    }

    /// <summary>Detaches and removes the first component of type <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The component type to remove.</typeparam>
    /// <returns><see langword="true"/> when a component was found and removed.</returns>
    public bool RemoveComponent<T>()
        where T : Component
    {
        var component = GetComponent<T>();
        return component is not null && RemoveComponent(component);
    }

    internal void DetachAllComponents()
    {
        for (var index = _components.Count - 1; index >= 0; index--)
        {
            var component = _components[index];
            _components.RemoveAt(index);
            var isTransform = ReferenceEquals(component, Transform);

            try
            {
                component.Detach();
            }
            finally
            {
                if (!isTransform)
                {
                    Scene.NotifyComponentRemoved(this, component);
                }
            }
        }
    }

    private void ThrowIfDestroyed()
    {
        if (IsDestroyed)
        {
            throw new InvalidOperationException("The entity has been destroyed.");
        }
    }
}
