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
}
