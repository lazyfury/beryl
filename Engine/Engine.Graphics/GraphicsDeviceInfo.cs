namespace Engine.Graphics;

/// <summary>
/// Identifies the active graphics backend and reports runtime capabilities.
/// Populated when the graphics device is initialized.
/// </summary>
public sealed record GraphicsDeviceInfo
{
    /// <summary>Backend name, for example "OpenGL".</summary>
    public required string Backend { get; init; }

    /// <summary>Parsed API version reported by the driver, for example 3.3.</summary>
    public required Version ApiVersion { get; init; }

    /// <summary>Full version string reported by the driver.</summary>
    public required string VersionString { get; init; }

    /// <summary>Vendor name reported by the driver.</summary>
    public required string Vendor { get; init; }

    /// <summary>Renderer name reported by the driver.</summary>
    public required string Renderer { get; init; }

    /// <summary>Shading language version string reported by the driver.</summary>
    public required string ShadingLanguageVersion { get; init; }
}
