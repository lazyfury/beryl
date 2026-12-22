namespace Engine.Audio;

/// <summary>Thrown when the audio backend or device cannot be initialized or used.</summary>
public class AudioException : Exception
{
    /// <summary>Creates an exception with the specified diagnostic message.</summary>
    /// <param name="message">The diagnostic message.</param>
    public AudioException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with the specified diagnostic message and inner exception.</summary>
    /// <param name="message">The diagnostic message.</param>
    /// <param name="innerException">The underlying exception.</param>
    public AudioException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
