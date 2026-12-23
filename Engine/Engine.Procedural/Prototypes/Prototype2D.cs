using System.Numerics;
using Engine.Assets;
using Engine.Graphics;
using Engine.Mathematics;
using Engine.Rendering;
using Engine.Scene;
using SceneType = Engine.Scene.Scene;

namespace Engine.Procedural.Prototypes;

/// <summary>Helpers for creating 2D prototype/graybox sprites (quads) from generated textures.</summary>
public static class Prototype2D
{
    /// <summary>
    /// Creates a scene entity with a <see cref="SpriteRenderer"/> quad using the given texture and
    /// optional region/size/tint. The caller keeps the texture asset alive while the entity renders.
    /// </summary>
    /// <param name="scene">Owning scene.</param>
    /// <param name="name">Entity name.</param>
    /// <param name="position">Local world position.</param>
    /// <param name="size">Quad size in world units.</param>
    /// <param name="texture">Texture asset (kept alive by the caller).</param>
    /// <param name="region">Optional pixel region; null uses the full texture.</param>
    /// <param name="color">Optional tint color; defaults to white.</param>
    /// <returns>The created entity.</returns>
    /// <exception cref="ArgumentNullException">Thrown when scene or texture is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when size is not finite/positive.</exception>
    public static Entity CreateQuad(
        SceneType scene,
        string name,
        Vector3 position,
        Vector2 size,
        TextureAsset texture,
        TextureRegion? region = null,
        Color? color = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(texture);

        if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0f || size.Y <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "Sprite size must be finite and positive.");
        }

        var entity = scene.CreateEntity(name);
        entity.Transform.LocalPosition = position;
        var sprite = entity.AddComponent<SpriteRenderer>();
        sprite.Texture = texture.Texture;
        sprite.SourceRegion = region;
        sprite.Size = size;
        sprite.Color = color ?? Color.White;
        return entity;
    }

    /// <summary>
    /// Creates a 2D prototype quad using a generated texture pattern. The caller owns the returned
    /// entity and the texture asset (dispose the asset on the graphics-context thread).
    /// </summary>
    /// <param name="device">Initialized graphics device.</param>
    /// <param name="scene">Owning scene.</param>
    /// <param name="name">Entity name.</param>
    /// <param name="position">Local world position.</param>
    /// <param name="size">Quad size in world units.</param>
    /// <param name="kind">Procedural texture kind.</param>
    /// <param name="textureOptions">Texture options; defaults are used when null.</param>
    /// <param name="color">Optional tint color; defaults to white.</param>
    /// <returns>A pair of the created entity and the generated texture asset to own/dispose.</returns>
    public static (Entity Entity, TextureAsset Texture) CreateGeneratedQuad(
        IGraphicsDevice device,
        SceneType scene,
        string name,
        Vector3 position,
        Vector2 size,
        Textures.ProceduralTextureKind kind,
        Textures.ProceduralTextureOptions? textureOptions = null,
        Color? color = null)
    {
        var texture = Textures.ProceduralTextures.CreateTexture(device, kind, textureOptions);
        var entity = CreateQuad(scene, name, position, size, texture, null, color);
        return (entity, texture);
    }
}
