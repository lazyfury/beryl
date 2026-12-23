using System.Numerics;

namespace Engine.Rendering;

/// <summary>
/// Orthographic 2D camera. Maps world units on the XY plane to the viewport; the camera looks
/// down -Z from +Z (right-handed, +Y up). Depth is mapped to [0, 1] by System.Numerics projection.
/// </summary>
public sealed class Camera2D
{
    private const float CameraDistance = 10f;
    private const float NearPlane = 0.1f;
    private const float FarPlane = 100f;

    /// <summary>Gets or sets the camera position in world units on the XY plane. Defaults to (0, 0).</summary>
    public Vector2 Position { get; set; } = Vector2.Zero;

    /// <summary>
    /// Gets or sets half of the visible vertical extent in world units. Must be positive.
    /// Defaults to 10 (visible height of 20 world units).
    /// </summary>
    public float OrthographicSize { get; set; } = 10f;

    /// <summary>Creates the world-to-view matrix for a camera at <see cref="Position"/> and z = +10.</summary>
    public Matrix4x4 GetViewMatrix() =>
        Matrix4x4.CreateTranslation(-Position.X, -Position.Y, -CameraDistance);

    /// <summary>
    /// Gets the world-space rectangle visible through this camera for the given viewport aspect ratio.
    /// </summary>
    /// <param name="aspectRatio">Viewport width divided by height; must be finite and positive.</param>
    /// <returns>The visible world bounds centered on <see cref="Position"/>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <see cref="OrthographicSize"/> is not finite/positive.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="aspectRatio"/> is not finite/positive.</exception>
    public WorldBounds2D GetVisibleWorldBounds(float aspectRatio)
    {
        if (OrthographicSize <= 0f || !float.IsFinite(OrthographicSize))
        {
            throw new InvalidOperationException("OrthographicSize must be finite and greater than zero.");
        }

        if (aspectRatio <= 0f || !float.IsFinite(aspectRatio))
        {
            throw new ArgumentOutOfRangeException(nameof(aspectRatio), aspectRatio, "Aspect ratio must be finite and greater than zero.");
        }

        var halfWidth = OrthographicSize * aspectRatio;
        var halfHeight = OrthographicSize;
        return new WorldBounds2D(
            Position.X - halfWidth,
            Position.Y - halfHeight,
            Position.X + halfWidth,
            Position.Y + halfHeight);
    }

    /// <summary>Creates the right-handed orthographic projection matrix.</summary>
    /// <param name="aspectRatio">Viewport width divided by height; must be positive.</param>
    /// <exception cref="InvalidOperationException">Thrown when <see cref="OrthographicSize"/> is not positive.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="aspectRatio"/> is not positive.</exception>
    public Matrix4x4 GetProjectionMatrix(float aspectRatio)
    {
        if (OrthographicSize <= 0f)
        {
            throw new InvalidOperationException("OrthographicSize must be greater than zero.");
        }

        if (aspectRatio <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(aspectRatio), aspectRatio, "Aspect ratio must be greater than zero.");
        }

        return Matrix4x4.CreateOrthographic(
            2f * OrthographicSize * aspectRatio,
            2f * OrthographicSize,
            NearPlane,
            FarPlane);
    }

    /// <summary>
    /// Creates the combined view-projection matrix using the row-vector convention:
    /// <c>View * Projection</c>.
    /// </summary>
    /// <param name="aspectRatio">Viewport width divided by height; must be positive.</param>
    public Matrix4x4 GetViewProjectionMatrix(float aspectRatio) =>
        GetViewMatrix() * GetProjectionMatrix(aspectRatio);

    /// <summary>
    /// Converts a screen-space position in logical client pixels (top-left origin, +Y down) to a
    /// world-space XY position on the camera plane.
    /// </summary>
    /// <param name="screenPosition">Mouse/screen position in logical client pixels.</param>
    /// <param name="viewportSize">Viewport size in logical client pixels (width/height positive).</param>
    /// <returns>World-space XY position.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <see cref="OrthographicSize"/> is not positive.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="viewportSize"/> is not finite/positive or the position is not finite.</exception>
    public Vector2 ScreenToWorld(Vector2 screenPosition, Vector2 viewportSize)
    {
        ValidateScreenMath(screenPosition, viewportSize);

        var aspectRatio = viewportSize.X / viewportSize.Y;
        var halfWidth = OrthographicSize * aspectRatio;
        var halfHeight = OrthographicSize;
        var normalizedX = ((screenPosition.X / viewportSize.X) * 2f) - 1f;
        var normalizedY = 1f - ((screenPosition.Y / viewportSize.Y) * 2f);

        return new Vector2(Position.X + (normalizedX * halfWidth), Position.Y + (normalizedY * halfHeight));
    }

    /// <summary>
    /// Converts a world-space XY position on the camera plane to screen-space logical client pixels
    /// (top-left origin, +Y down).
    /// </summary>
    /// <param name="worldPosition">World-space XY position.</param>
    /// <param name="viewportSize">Viewport size in logical client pixels (width/height positive).</param>
    /// <returns>Screen position in logical client pixels.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <see cref="OrthographicSize"/> is not positive.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="viewportSize"/> is not finite/positive or the position is not finite.</exception>
    public Vector2 WorldToScreen(Vector2 worldPosition, Vector2 viewportSize)
    {
        ValidateScreenMath(worldPosition, viewportSize);

        var aspectRatio = viewportSize.X / viewportSize.Y;
        var halfWidth = OrthographicSize * aspectRatio;
        var halfHeight = OrthographicSize;
        var normalizedX = (worldPosition.X - Position.X) / halfWidth;
        var normalizedY = (worldPosition.Y - Position.Y) / halfHeight;

        return new Vector2(
            (normalizedX + 1f) * 0.5f * viewportSize.X,
            (1f - normalizedY) * 0.5f * viewportSize.Y);
    }

    private void ValidateScreenMath(Vector2 position, Vector2 viewportSize)
    {
        if (OrthographicSize <= 0f || !float.IsFinite(OrthographicSize))
        {
            throw new InvalidOperationException("OrthographicSize must be finite and greater than zero.");
        }

        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(position), position, "Position components must be finite.");
        }

        if (!float.IsFinite(viewportSize.X) || !float.IsFinite(viewportSize.Y) ||
            viewportSize.X <= 0f || viewportSize.Y <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(viewportSize),
                viewportSize,
                "Viewport width and height must be finite and greater than zero.");
        }
    }
}
