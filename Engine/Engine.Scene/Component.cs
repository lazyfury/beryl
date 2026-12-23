namespace Engine.Scene;

/// <summary>
/// Base class for data and state attached to an <see cref="Entity"/>.
/// Components are passive: their lifecycle hooks are invoked centrally by the owning
/// entity/scene and they must not drive the global game loop.
/// </summary>
public abstract class Component
{
    /// <summary>
    /// Gets the entity this component is attached to, or <see langword="null"/> when detached.
    /// </summary>
    public Entity? Entity { get; private set; }

    /// <summary>Gets whether the component is currently attached to an entity.</summary>
    public bool IsAttached => Entity is not null;

    /// <summary>
    /// Called once when the component has been attached to an entity.
    /// The <see cref="Entity"/> property is already set when this runs.
    /// </summary>
    protected internal virtual void OnAttach()
    {
    }

    /// <summary>
    /// Called once when the component is being detached from its entity.
    /// The <see cref="Entity"/> property is still set while this runs.
    /// </summary>
    protected internal virtual void OnDetach()
    {
    }

    internal void Attach(Entity entity)
    {
        Entity = entity;

        try
        {
            OnAttach();
        }
        catch
        {
            Entity = null;
            throw;
        }
    }

    internal void Detach()
    {
        try
        {
            OnDetach();
        }
        finally
        {
            Entity = null;
        }
    }
}
