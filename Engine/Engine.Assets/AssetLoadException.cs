namespace Engine.Assets;

/// <summary>Thrown when an asset cannot be read, decoded, or interpreted.</summary>
public class AssetLoadException : Exception
{
    /// <summary>Creates an exception with the specified diagnostic message.</summary>
    /// <param name="message">The diagnostic message.</param>
    public AssetLoadException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with the specified diagnostic message and inner exception.</summary>
    /// <param name="message">The diagnostic message.</param>
    /// <param name="innerException">The underlying exception.</param>
    public AssetLoadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
