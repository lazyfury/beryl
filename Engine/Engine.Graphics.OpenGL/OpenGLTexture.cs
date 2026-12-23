using System.Runtime.InteropServices;
using Engine.Graphics;
using Silk.NET.OpenGL;

namespace Engine.Graphics.OpenGL;

internal sealed class OpenGLTexture : ITexture
{
    private readonly GL _gl;
    private uint _handle;

    private OpenGLTexture(GL gl, uint handle, int width, int height)
    {
        _gl = gl;
        _handle = handle;
        Width = width;
        Height = height;
    }

    public int Width { get; }

    public int Height { get; }

    internal static OpenGLTexture Create(GL gl, TextureDescription description)
    {
        if (description.Width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(description), description.Width, "Texture width must be greater than zero.");
        }

        if (description.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(description), description.Height, "Texture height must be greater than zero.");
        }

        if (description.Format != TextureFormat.Rgba8)
        {
            throw new NotSupportedException($"Texture format '{description.Format}' is not supported by the OpenGL backend.");
        }

        var expectedLength = checked(description.Width * description.Height * 4);
        if (description.Pixels.Length != expectedLength)
        {
            throw new ArgumentException(
                $"Texture pixel data length {description.Pixels.Length} does not match the expected {expectedLength} bytes " +
                $"for a {description.Width}x{description.Height} Rgba8 texture.",
                nameof(description));
        }

        var maxTextureSize = gl.GetInteger(GLEnum.MaxTextureSize);
        if (maxTextureSize > 0 &&
            (description.Width > maxTextureSize || description.Height > maxTextureSize))
        {
            throw new ArgumentOutOfRangeException(
                nameof(description),
                $"Texture size {description.Width}x{description.Height} exceeds the OpenGL maximum {maxTextureSize}.");
        }

        var previousTexture = (uint)gl.GetInteger(GLEnum.TextureBinding2D);
        var handle = gl.GenTexture();
        if (handle == 0)
        {
            throw new GraphicsException("Failed to create an OpenGL texture.");
        }

        var texture = new OpenGLTexture(gl, handle, description.Width, description.Height);

        try
        {
            gl.BindTexture(TextureTarget.Texture2D, handle);

            var pixels = description.Pixels.Span;
            ref var firstByte = ref MemoryMarshal.GetReference(pixels);
            gl.TexImage2D<byte>(
                TextureTarget.Texture2D,
                0,
                InternalFormat.Rgba8,
                (uint)description.Width,
                (uint)description.Height,
                0,
                PixelFormat.Rgba,
                PixelType.UnsignedByte,
                ref firstByte);

            var minFilter = description.Filter == TextureFilter.Nearest
                ? TextureMinFilter.Nearest
                : TextureMinFilter.Linear;
            var magFilter = description.Filter == TextureFilter.Nearest
                ? TextureMagFilter.Nearest
                : TextureMagFilter.Linear;
            var wrap = description.Wrap == TextureWrap.Repeat
                ? TextureWrapMode.Repeat
                : TextureWrapMode.ClampToEdge;

            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)minFilter);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)magFilter);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)wrap);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)wrap);

            return texture;
        }
        catch (Exception exception)
        {
            gl.DeleteTexture(handle);
            throw new GraphicsException("Failed to upload the OpenGL texture.", exception);
        }
        finally
        {
            gl.BindTexture(TextureTarget.Texture2D, previousTexture);
        }
    }

    public void Bind(int slot)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);

        if (slot is < 0 or >= 32)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "Texture slot must be between 0 and 31.");
        }

        _gl.ActiveTexture(TextureUnit.Texture0 + slot);
        _gl.BindTexture(TextureTarget.Texture2D, _handle);
    }

    public void UpdateRegion(int x, int y, int width, int height, ReadOnlyMemory<byte> pixels)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);

        if (x < 0 || y < 0 || width <= 0 || height <= 0 ||
            (long)x + width > Width || (long)y + height > Height)
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                $"Update region ({x},{y} {width}x{height}) exceeds texture bounds {Width}x{Height}.");
        }

        var expected = checked(width * height * 4);

        if (pixels.Length != expected)
        {
            throw new ArgumentException(
                $"Pixel data length {pixels.Length} does not match expected {expected} bytes for {width}x{height} RGBA8.",
                nameof(pixels));
        }

        var previousTexture = (uint)_gl.GetInteger(GLEnum.TextureBinding2D);
        _gl.BindTexture(TextureTarget.Texture2D, _handle);

        try
        {
            var span = pixels.Span;
            ref var firstByte = ref MemoryMarshal.GetReference(span);
            _gl.TexSubImage2D<byte>(
                TextureTarget.Texture2D,
                0,
                x,
                y,
                (uint)width,
                (uint)height,
                PixelFormat.Rgba,
                PixelType.UnsignedByte,
                ref firstByte);
        }
        finally
        {
            _gl.BindTexture(TextureTarget.Texture2D, previousTexture);
        }
    }

    public void Dispose()
    {
        var handle = _handle;
        if (handle == 0)
        {
            return;
        }

        _handle = 0;
        _gl.DeleteTexture(handle);
    }
}
