using System.Numerics;

namespace Engine.Rendering;

/// <summary>
/// Perspective 3D camera using the engine's right-handed convention (+X right, +Y up, -Z forward)
/// and System.Numerics row-vector matrices. Looks from <see cref="Position"/> toward
/// <see cref="Target"/>.
/// </summary>
public sealed class Camera3D
{
    private Vector3 _position = new(0f, 0f, 5f);
    private Vector3 _target = Vector3.Zero;
    private Vector3 _up = Vector3.UnitY;
    private float _fieldOfView = 60f;
    private float _nearPlane = 0.1f;
    private float _farPlane = 100f;

    /// <summary>Gets or sets the camera position in world units. Defaults to (0, 0, 5).</summary>
    public Vector3 Position
    {
        get => _position;
        set
        {
            Finite(value, nameof(value));
            _position = value;
        }
    }

    /// <summary>Gets or sets the world-space look target. Defaults to the origin.</summary>
    public Vector3 Target
    {
        get => _target;
        set
        {
            Finite(value, nameof(value));
            _target = value;
        }
    }

    /// <summary>Gets or sets the up vector (finite, non-zero). Defaults to +Y.</summary>
    public Vector3 Up
    {
        get => _up;
        set
        {
            Finite(value, nameof(value));

            if (value.LengthSquared() < 1e-12f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Up vector must not be zero.");
            }

            _up = value;
        }
    }

    /// <summary>Gets or sets the vertical field of view in degrees (finite, between 0 and 180 exclusive). Defaults to 60.</summary>
    public float FieldOfView
    {
        get => _fieldOfView;
        set
        {
            if (!float.IsFinite(value) || value <= 0f || value >= 180f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "FieldOfView must be between 0 and 180 degrees.");
            }

            _fieldOfView = value;
        }
    }

    /// <summary>Gets or sets the near clip plane distance (finite, greater than zero). Defaults to 0.1.</summary>
    public float NearPlane
    {
        get => _nearPlane;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "NearPlane must be finite and greater than zero.");
            }

            _nearPlane = value;
        }
    }

    /// <summary>Gets or sets the far clip plane distance (finite, greater than <see cref="NearPlane"/>). Defaults to 100.</summary>
    public float FarPlane
    {
        get => _farPlane;
        set
        {
            if (!float.IsFinite(value) || value <= _nearPlane)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "FarPlane must be finite and greater than NearPlane.");
            }

            _farPlane = value;
        }
    }

    /// <summary>Creates the view matrix (right-handed look-at, row-vector convention).</summary>
    /// <exception cref="InvalidOperationException">Thrown when the look direction is degenerate or up is collinear with it.</exception>
    public Matrix4x4 GetViewMatrix()
    {
        var direction = _target - _position;

        if (direction.LengthSquared() < 1e-12f)
        {
            throw new InvalidOperationException("Camera Position and Target must not be equal.");
        }

        if (Vector3.Cross(direction, _up).LengthSquared() < 1e-12f)
        {
            throw new InvalidOperationException("Camera Up vector must not be collinear with the look direction.");
        }

        return Matrix4x4.CreateLookAt(_position, _target, _up);
    }

    /// <summary>Creates the right-handed perspective projection matrix.</summary>
    /// <param name="aspectRatio">Viewport width divided by height; must be finite and positive.</param>
    /// <returns>The projection matrix.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="aspectRatio"/> is not finite or not positive.</exception>
    public Matrix4x4 GetProjectionMatrix(float aspectRatio)
    {
        if (!float.IsFinite(aspectRatio) || aspectRatio <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(aspectRatio), aspectRatio, "Aspect ratio must be finite and positive.");
        }

        return Matrix4x4.CreatePerspectiveFieldOfView(
            _fieldOfView * (MathF.PI / 180f),
            aspectRatio,
            _nearPlane,
            _farPlane);
    }

    /// <summary>Creates the combined view-projection matrix (<c>View * Projection</c> for row vectors).</summary>
    /// <param name="aspectRatio">Viewport width divided by height; must be finite and positive.</param>
    public Matrix4x4 GetViewProjectionMatrix(float aspectRatio) =>
        GetViewMatrix() * GetProjectionMatrix(aspectRatio);

    private static void Finite(Vector3 value, string paramName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Vector components must be finite.");
        }
    }
}
