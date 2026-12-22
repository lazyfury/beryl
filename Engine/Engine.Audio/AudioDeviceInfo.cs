namespace Engine.Audio;

/// <summary>Describes an initialized audio backend and the active device/context.</summary>
public sealed record AudioDeviceInfo
{
    /// <summary>Backend name, for example "OpenAL".</summary>
    public required string Backend { get; init; }

    /// <summary>Version string reported by the audio backend/device.</summary>
    public required string Version { get; init; }

    /// <summary>Vendor name reported by the audio backend/device.</summary>
    public required string Vendor { get; init; }

    /// <summary>Renderer/device name reported by the audio backend.</summary>
    public required string Renderer { get; init; }
}
