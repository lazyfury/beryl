using System.Buffers.Binary;
using Engine.Assets;

namespace Engine.Audio;

/// <summary>
/// Loads uncompressed PCM WAV files (16-bit, mono or stereo) into <see cref="AudioClip"/> instances.
/// Unknown RIFF chunks are skipped; unsupported or truncated files throw <see cref="AssetLoadException"/>.
/// </summary>
public sealed class WavLoader(AssetLoadLimits? limits = null) : IAssetLoader<AudioClip>
{
    private const int WavHeaderSize = 12;
    private const int ChunkHeaderSize = 8;
    private const int MinimumFormatChunkSize = 16;
    private const ushort PcmFormat = 1;
    private const ushort SupportedBitsPerSample = 16;

    private readonly AssetLoadLimits _limits = limits ?? AssetLoadLimits.Default;

    /// <summary>Loads and decodes a WAV file from disk.</summary>
    /// <param name="fullPath">Resolved absolute path to the WAV file.</param>
    /// <returns>The decoded audio clip.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="fullPath"/> is null or empty.</exception>
    /// <exception cref="AssetLoadException">Thrown when the file is too large, cannot be read, exceeds limits, or cannot be decoded.</exception>
    public AudioClip Load(string fullPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(fullPath);

        byte[] bytes;

        try
        {
            var info = new FileInfo(fullPath);
            if (info.Exists && info.Length > _limits.MaxFileBytes)
            {
                throw new AssetLoadException(
                    $"Audio file '{fullPath}' is {info.Length} bytes, exceeding the limit of {_limits.MaxFileBytes} bytes.");
            }

            bytes = File.ReadAllBytes(fullPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new AssetLoadException($"Failed to read audio file '{fullPath}': {exception.Message}", exception);
        }

        try
        {
            return Decode(bytes, _limits);
        }
        catch (AssetLoadException exception)
        {
            throw new AssetLoadException($"Failed to decode WAV file '{fullPath}': {exception.Message}", exception);
        }
    }

    /// <summary>Decodes a WAV file from an in-memory byte buffer.</summary>
    /// <param name="data">Encoded WAV bytes.</param>
    /// <param name="limits">Optional resource limits; defaults to <see cref="AssetLoadLimits.Default"/>.</param>
    /// <returns>The decoded audio clip.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="AssetLoadException">Thrown when the data is too large, exceeds limits, or is not a supported PCM16 WAV file.</exception>
    public static AudioClip LoadFromMemory(byte[] data, AssetLoadLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Decode(data, limits ?? AssetLoadLimits.Default);
    }

    private static AudioClip Decode(ReadOnlySpan<byte> data, AssetLoadLimits limits)
    {
        if (data.Length > limits.MaxFileBytes)
        {
            throw new AssetLoadException(
                $"WAV data is {data.Length} bytes, exceeding the limit of {limits.MaxFileBytes} bytes.");
        }

        if (data.Length < WavHeaderSize ||
            !data[..4].SequenceEqual("RIFF"u8) ||
            !data.Slice(8, 4).SequenceEqual("WAVE"u8))
        {
            throw new AssetLoadException("Data is not a RIFF/WAVE file.");
        }

        ushort? formatTag = null;
        ushort? channelCount = null;
        int? sampleRate = null;
        ushort? bitsPerSample = null;
        var hasFormat = false;
        var hasData = false;
        var dataOffset = 0;
        var dataSize = 0;
        var position = WavHeaderSize;

        while (position + ChunkHeaderSize <= data.Length)
        {
            var chunkId = data.Slice(position, 4);
            var chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(position + 4, 4));
            var payloadStart = position + ChunkHeaderSize;

            if (chunkSize > (uint)(data.Length - payloadStart))
            {
                throw new AssetLoadException($"WAV chunk at offset {position} is truncated.");
            }

            var payloadLength = (int)chunkSize;

            if (chunkId.SequenceEqual("fmt "u8))
            {
                if (payloadLength < MinimumFormatChunkSize)
                {
                    throw new AssetLoadException($"WAV 'fmt ' chunk is too small ({payloadLength} bytes).");
                }

                formatTag = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(payloadStart, 2));
                channelCount = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(payloadStart + 2, 2));
                var rate = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(payloadStart + 4, 4));
                sampleRate = rate > int.MaxValue ? -1 : (int)rate;
                bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(payloadStart + 14, 2));
                hasFormat = true;
            }
            else if (chunkId.SequenceEqual("data"u8))
            {
                dataOffset = payloadStart;
                dataSize = payloadLength;
                hasData = true;
            }

            // RIFF chunks are word-aligned: odd-sized payloads have one padding byte.
            position = payloadStart + payloadLength + (payloadLength & 1);

            if (position > data.Length)
            {
                throw new AssetLoadException("WAV chunk padding exceeds the file length.");
            }
        }

        if (!hasFormat)
        {
            throw new AssetLoadException("WAV file is missing a 'fmt ' chunk.");
        }

        if (formatTag != PcmFormat)
        {
            throw new AssetLoadException($"Unsupported WAV format tag {formatTag}; only uncompressed PCM (1) is supported.");
        }

        if (channelCount is not (1 or 2))
        {
            throw new AssetLoadException($"Unsupported WAV channel count {channelCount}; only mono (1) and stereo (2) are supported.");
        }

        if (sampleRate is null or <= 0)
        {
            throw new AssetLoadException("WAV sample rate is missing or invalid.");
        }

        if (sampleRate.Value > limits.MaxAudioSampleRate)
        {
            throw new AssetLoadException(
                $"WAV sample rate {sampleRate.Value} exceeds the limit of {limits.MaxAudioSampleRate} Hz.");
        }

        if (bitsPerSample != SupportedBitsPerSample)
        {
            throw new AssetLoadException($"Unsupported WAV bits per sample {bitsPerSample}; only 16-bit PCM is supported.");
        }

        if (!hasData)
        {
            throw new AssetLoadException("WAV file is missing a 'data' chunk.");
        }

        var channels = channelCount.Value;
        var bytesPerFrame = channels * sizeof(short);

        if (dataSize <= 0)
        {
            throw new AssetLoadException("WAV 'data' chunk is empty.");
        }

        if (dataSize % bytesPerFrame != 0)
        {
            throw new AssetLoadException(
                $"WAV 'data' chunk size {dataSize} is not a multiple of the frame size {bytesPerFrame}.");
        }

        var sampleCount = dataSize / sizeof(short);
        if (sampleCount > limits.MaxAudioSamples)
        {
            throw new AssetLoadException(
                $"WAV contains {sampleCount} samples, exceeding the limit of {limits.MaxAudioSamples}.");
        }

        var samples = new short[sampleCount];
        var payload = data.Slice(dataOffset, dataSize);

        for (var index = 0; index < samples.Length; index++)
        {
            samples[index] = BinaryPrimitives.ReadInt16LittleEndian(payload.Slice(index * sizeof(short), sizeof(short)));
        }

        return new AudioClip(samples, sampleRate.Value, channels);
    }
}
