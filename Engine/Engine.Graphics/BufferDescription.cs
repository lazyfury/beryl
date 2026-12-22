namespace Engine.Graphics;

/// <summary>Intended update frequency of a GPU buffer.</summary>
public enum BufferUsage
{
    /// <summary>Data is uploaded rarely; the backend may place it in device memory.</summary>
    Static,

    /// <summary>Data is updated frequently (per frame or per batch).</summary>
    Dynamic,
}

/// <summary>CPU-side description of a GPU buffer.</summary>
/// <param name="SizeInBytes">Buffer capacity in bytes; must be positive.</param>
/// <param name="Usage">Intended update frequency; defaults to <see cref="BufferUsage.Static"/>.</param>
public sealed record BufferDescription(int SizeInBytes, BufferUsage Usage = BufferUsage.Static);
