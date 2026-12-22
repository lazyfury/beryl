namespace Engine.Graphics;

/// <summary>Thrown when graphics initialization or a graphics operation fails.</summary>
public class GraphicsException : Exception
{
    /// <summary>Creates an exception with the specified diagnostic message.</summary>
    /// <param name="message">The diagnostic message.</param>
    public GraphicsException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with the specified diagnostic message and inner exception.</summary>
    /// <param name="message">The diagnostic message.</param>
    /// <param name="innerException">The underlying exception.</param>
    public GraphicsException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
