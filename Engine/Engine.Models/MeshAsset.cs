using System.Numerics;
using Engine.Rendering;

namespace Engine.Models;

/// <summary>
/// Asset wrapper owning a GPU <see cref="Rendering.Mesh"/> plus its local-space bounds.
/// Disposing the asset (or releasing its last <see cref="AssetHandle{T}"/>) disposes the mesh;
/// this must happen while the graphics context is current, before the device is disposed.
/// </summary>
public sealed class MeshAsset : IDisposable
{
    private Mesh? _mesh;

    /// <summary>Creates a mesh asset taking ownership of <paramref name="mesh"/>.</summary>
    /// <param name="mesh">GPU mesh; must not be null.</param>
    /// <param name="boundsMin">Minimum local-space corner of the mesh bounds.</param>
    /// <param name="boundsMax">Maximum local-space corner of the mesh bounds.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="mesh"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when bounds are non-finite or inverted.</exception>
    public MeshAsset(Mesh mesh, Vector3 boundsMin, Vector3 boundsMax)
    {
        ArgumentNullException.ThrowIfNull(mesh);

        if (!IsFinite(boundsMin) || !IsFinite(boundsMax))
        {
            mesh.Dispose();
            throw new ArgumentOutOfRangeException(nameof(boundsMin), "Mesh bounds must be finite.");
        }

        if (boundsMin.X > boundsMax.X || boundsMin.Y > boundsMax.Y || boundsMin.Z > boundsMax.Z)
        {
            mesh.Dispose();
            throw new ArgumentOutOfRangeException(nameof(boundsMin), "Mesh bounds minimum must not exceed maximum.");
        }

        _mesh = mesh;
        VertexCount = mesh.VertexCount;
        IndexCount = mesh.IndexCount;
        BoundsMin = boundsMin;
        BoundsMax = boundsMax;
    }

    /// <summary>Gets the number of vertices.</summary>
    public int VertexCount { get; }

    /// <summary>Gets the number of indices (three per triangle).</summary>
    public int IndexCount { get; }

    /// <summary>Gets the minimum local-space bounds corner.</summary>
    public Vector3 BoundsMin { get; }

    /// <summary>Gets the maximum local-space bounds corner.</summary>
    public Vector3 BoundsMax { get; }

    /// <summary>Gets the bounds size (<see cref="BoundsMax"/> - <see cref="BoundsMin"/>).</summary>
    public Vector3 BoundsSize => BoundsMax - BoundsMin;

    /// <summary>Gets whether this asset has been disposed.</summary>
    public bool IsDisposed => _mesh is null;

    /// <summary>Gets the owned GPU mesh.</summary>
    /// <exception cref="ObjectDisposedException">Thrown when the asset has been disposed.</exception>
    public Mesh Mesh => _mesh ?? throw new ObjectDisposedException(nameof(MeshAsset));

    /// <summary>Disposes the owned mesh. Idempotent.</summary>
    public void Dispose()
    {
        var mesh = _mesh;
        if (mesh is null)
        {
            return;
        }

        _mesh = null;
        mesh.Dispose();
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
