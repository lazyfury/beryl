using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Graphics;
using Silk.NET.OpenGL;

namespace Engine.Graphics.OpenGL;

internal sealed class OpenGLShader : IShader
{
    private readonly GL _gl;
    private readonly Dictionary<string, int> _uniformLocations = new(StringComparer.Ordinal);
    private uint _program;

    private OpenGLShader(GL gl, uint program)
    {
        _gl = gl;
        _program = program;
    }

    internal static OpenGLShader Create(GL gl, ShaderDescription description)
    {
        ArgumentNullException.ThrowIfNull(description);

        if (string.IsNullOrWhiteSpace(description.VertexSource))
        {
            throw new ArgumentException("Vertex shader source must not be empty.", nameof(description));
        }

        if (string.IsNullOrWhiteSpace(description.FragmentSource))
        {
            throw new ArgumentException("Fragment shader source must not be empty.", nameof(description));
        }

        uint vertexShader = 0;
        uint fragmentShader = 0;
        uint program = 0;

        try
        {
            vertexShader = CompileStage(gl, ShaderType.VertexShader, description.VertexSource, "vertex");
            fragmentShader = CompileStage(gl, ShaderType.FragmentShader, description.FragmentSource, "fragment");

            program = gl.CreateProgram();
            if (program == 0)
            {
                throw new GraphicsException("Failed to create an OpenGL shader program.");
            }

            gl.AttachShader(program, vertexShader);
            gl.AttachShader(program, fragmentShader);
            gl.LinkProgram(program);

            if (gl.GetProgram(program, ProgramPropertyARB.LinkStatus) == 0)
            {
                var infoLog = gl.GetProgramInfoLog(program);
                throw new GraphicsException($"Failed to link the shader program: {infoLog}");
            }

            gl.DetachShader(program, vertexShader);
            gl.DetachShader(program, fragmentShader);
            gl.DeleteShader(vertexShader);
            gl.DeleteShader(fragmentShader);

            return new OpenGLShader(gl, program);
        }
        catch
        {
            if (program != 0)
            {
                gl.DeleteProgram(program);
            }

            if (vertexShader != 0)
            {
                gl.DeleteShader(vertexShader);
            }

            if (fragmentShader != 0)
            {
                gl.DeleteShader(fragmentShader);
            }

            throw;
        }
    }

    public void Bind()
    {
        ObjectDisposedException.ThrowIf(_program == 0, this);
        _gl.UseProgram(_program);
    }

    public void SetUniform(string name, int value)
    {
        _gl.Uniform1(GetUniformLocation(name), value);
    }

    public void SetUniform(string name, float value)
    {
        _gl.Uniform1(GetUniformLocation(name), value);
    }

    public void SetUniform(string name, Vector2 value)
    {
        _gl.Uniform2(GetUniformLocation(name), value.X, value.Y);
    }

    public void SetUniform(string name, Vector3 value)
    {
        _gl.Uniform3(GetUniformLocation(name), value.X, value.Y, value.Z);
    }

    public void SetUniform(string name, Matrix4x4 value)
    {
        var location = GetUniformLocation(name);
        var matrix = value;
        var floats = MemoryMarshal.Cast<Matrix4x4, float>(MemoryMarshal.CreateReadOnlySpan(ref matrix, 1));
        _gl.UniformMatrix4(location, false, floats);
    }

    public void Dispose()
    {
        var program = _program;
        if (program == 0)
        {
            return;
        }

        _program = 0;
        _uniformLocations.Clear();
        _gl.DeleteProgram(program);
    }

    private static uint CompileStage(GL gl, ShaderType stage, string source, string stageName)
    {
        var shader = gl.CreateShader(stage);
        if (shader == 0)
        {
            throw new GraphicsException($"Failed to create the OpenGL {stageName} shader.");
        }

        gl.ShaderSource(shader, source);
        gl.CompileShader(shader);

        if (gl.GetShader(shader, ShaderParameterName.CompileStatus) == 0)
        {
            var infoLog = gl.GetShaderInfoLog(shader);
            gl.DeleteShader(shader);
            throw new GraphicsException($"Failed to compile the {stageName} shader: {infoLog}");
        }

        return shader;
    }

    private int GetUniformLocation(string name)
    {
        ObjectDisposedException.ThrowIf(_program == 0, this);
        ArgumentException.ThrowIfNullOrEmpty(name);

        if (_uniformLocations.TryGetValue(name, out var location))
        {
            return location;
        }

        location = _gl.GetUniformLocation(_program, name);
        if (location < 0)
        {
            throw new GraphicsException($"Uniform '{name}' was not found in the shader program.");
        }

        _uniformLocations[name] = location;
        return location;
    }
}
