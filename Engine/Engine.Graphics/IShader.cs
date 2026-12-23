using System.Numerics;

namespace Engine.Graphics;

/// <summary>
/// Backend-agnostic shader program. Owned and disposed by the caller while the graphics
/// context is current, before the graphics device is disposed.
/// </summary>
public interface IShader : IDisposable
{
    /// <summary>Binds this program for subsequent uniform updates and draw calls.</summary>
    void Bind();

    /// <summary>Sets an integer uniform by name.</summary>
    /// <param name="name">Uniform name in the shader source.</param>
    /// <param name="value">Value to assign.</param>
    void SetUniform(string name, int value);

    /// <summary>Sets a float uniform by name.</summary>
    /// <param name="name">Uniform name in the shader source.</param>
    /// <param name="value">Value to assign.</param>
    void SetUniform(string name, float value);

    /// <summary>Sets a 2-component vector uniform by name.</summary>
    /// <param name="name">Uniform name in the shader source.</param>
    /// <param name="value">Value to assign.</param>
    void SetUniform(string name, Vector2 value);

    /// <summary>Sets a 3-component vector uniform by name.</summary>
    /// <param name="name">Uniform name in the shader source.</param>
    /// <param name="value">Value to assign.</param>
    void SetUniform(string name, Vector3 value);

    /// <summary>
    /// Sets a 4x4 matrix uniform by name. The matrix is uploaded as stored by
    /// <see cref="Matrix4x4"/>; shaders multiply it in column-vector form
    /// (<c>uMatrix * vec4(position, 1.0)</c>), which is equivalent to the engine's
    /// row-vector composition on the CPU (see ADR-006).
    /// </summary>
    /// <param name="name">Uniform name in the shader source.</param>
    /// <param name="value">Matrix to assign.</param>
    void SetUniform(string name, Matrix4x4 value);
}
