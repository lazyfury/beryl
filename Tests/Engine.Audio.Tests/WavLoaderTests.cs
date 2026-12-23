using System.Buffers.Binary;
using System.Text;
using Engine.Assets;
using Engine.Audio;

namespace Engine.Audio.Tests;

public class WavLoaderTests
{
    [Fact]
    public void LoadFromMemory_DecodesMono16BitPcm()
    {
        var samples = new short[] { 0, 1000, -1000, 32767 };
        var wav = BuildWav(samples, 44100, channels: 1);

        var clip = WavLoader.LoadFromMemory(wav);

        Assert.Equal(44100, clip.SampleRate);
        Assert.Equal(1, clip.ChannelCount);
        Assert.Equal(4, clip.SampleFrameCount);
        Assert.Equal(samples, clip.Samples.ToArray());
    }

    [Fact]
    public void LoadFromMemory_DecodesStereo16BitPcm()
    {
        var samples = new short[] { 1, -1, 2, -2 };
        var wav = BuildWav(samples, 48000, channels: 2);

        var clip = WavLoader.LoadFromMemory(wav);

        Assert.Equal(48000, clip.SampleRate);
        Assert.Equal(2, clip.ChannelCount);
        Assert.Equal(2, clip.SampleFrameCount);
        Assert.Equal(samples, clip.Samples.ToArray());
    }

    [Fact]
    public void LoadFromMemory_SkipsUnknownChunksIncludingOddSizedPadding()
    {
        var samples = new short[] { 10, 20 };
        var wav = BuildWav(samples, 22050, channels: 1, includeExtraChunks: true);

        var clip = WavLoader.LoadFromMemory(wav);

        Assert.Equal(22050, clip.SampleRate);
        Assert.Equal(samples, clip.Samples.ToArray());
    }

    [Fact]
    public void LoadFromMemory_NullData_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => WavLoader.LoadFromMemory(null!));
    }

    [Fact]
    public void LoadFromMemory_ExceedingLimits_ThrowsAssetLoadException()
    {
        var wav = BuildWav([1, 2, 3, 4], 44100, channels: 1);

        Assert.Throws<AssetLoadException>(() =>
            WavLoader.LoadFromMemory(wav, new AssetLoadLimits(maxFileBytes: 10)));
        Assert.Throws<AssetLoadException>(() =>
            WavLoader.LoadFromMemory(wav, new AssetLoadLimits(maxAudioSamples: 2)));
        Assert.Throws<AssetLoadException>(() =>
            WavLoader.LoadFromMemory(wav, new AssetLoadLimits(maxAudioSampleRate: 22050)));

        var clip = WavLoader.LoadFromMemory(wav, new AssetLoadLimits(
            maxAudioSamples: 4,
            maxAudioSampleRate: 44100));
        Assert.Equal(4, clip.SampleFrameCount);
    }

    [Fact]
    public void Load_DecodesFile_AndMissingFileThrowsAssetLoadException()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
        File.WriteAllBytes(path, BuildWav([5, 6], 8000, channels: 1));

        try
        {
            var loader = new WavLoader();
            var clip = loader.Load(path);

            Assert.Equal(8000, clip.SampleRate);
            Assert.Equal(new short[] { 5, 6 }, clip.Samples.ToArray());

            Assert.Throws<ArgumentException>(() => loader.Load(string.Empty));
            Assert.Throws<AssetLoadException>(() => loader.Load(path + ".missing"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LoadFromMemory_InvalidHeaderOrTruncatedData_ThrowsAssetLoadException()
    {
        Assert.Throws<AssetLoadException>(() => WavLoader.LoadFromMemory([]));
        Assert.Throws<AssetLoadException>(() => WavLoader.LoadFromMemory("RIFF"u8.ToArray()));
        Assert.Throws<AssetLoadException>(() => WavLoader.LoadFromMemory(Encoding.ASCII.GetBytes("NOPE0000WAVE")));
        Assert.Throws<AssetLoadException>(() => WavLoader.LoadFromMemory(Encoding.ASCII.GetBytes("RIFF0000NOPE")));
    }

    [Theory]
    [InlineData((ushort)3, (ushort)1, 44100, (ushort)16)] // IEEE float format tag
    [InlineData((ushort)1, (ushort)3, 44100, (ushort)16)] // unsupported channels
    [InlineData((ushort)1, (ushort)1, 0, (ushort)16)] // invalid sample rate
    [InlineData((ushort)1, (ushort)1, 44100, (ushort)8)] // unsupported bits per sample
    public void LoadFromMemory_UnsupportedFormat_ThrowsAssetLoadException(
        ushort formatTag,
        ushort channels,
        int sampleRate,
        ushort bitsPerSample)
    {
        var wav = BuildWav(
            [1, 2],
            sampleRate,
            channels,
            formatTag: formatTag,
            bitsPerSample: bitsPerSample);

        Assert.Throws<AssetLoadException>(() => WavLoader.LoadFromMemory(wav));
    }

    [Fact]
    public void LoadFromMemory_MissingChunksOrInvalidSizes_ThrowAssetLoadException()
    {
        // Missing fmt
        Assert.Throws<AssetLoadException>(() => WavLoader.LoadFromMemory(BuildWavWithoutFmt()));
        // Missing data
        Assert.Throws<AssetLoadException>(() => WavLoader.LoadFromMemory(BuildWavWithoutData()));
        // Empty data
        Assert.Throws<AssetLoadException>(() => WavLoader.LoadFromMemory(BuildWav([], 44100, 1)));
        // Truncated chunk payload
        var truncated = BuildWav([1, 2], 44100, 1);
        Assert.Throws<AssetLoadException>(() => WavLoader.LoadFromMemory(truncated[..^2]));
        // Stereo data size not a multiple of frame size (3 bytes)
        Assert.Throws<AssetLoadException>(() => WavLoader.LoadFromMemory(BuildWavWithRawDataSize(3, channels: 2)));
    }

    [Fact]
    public void WavLoader_IntegratesWithAssetManagerCache()
    {
        var root = Path.Combine(Path.GetTempPath(), "mygameengine-audio-tests");
        var audioDir = Path.Combine(root, "Audio");
        Directory.CreateDirectory(audioDir);
        var path = Path.Combine(audioDir, "tone.wav");
        File.WriteAllBytes(path, BuildWav([7, 8], 11025, 1));

        try
        {
            var manager = new AssetManager(root);
            manager.RegisterLoader(new WavLoader());

            var first = manager.Load<AudioClip>("Audio/tone.wav");
            var second = manager.Load<AudioClip>("Audio\\tone.wav");

            Assert.Same(first.Asset, second.Asset);
            Assert.Equal(1, manager.LoadedAssetCount);
            Assert.Equal(new short[] { 7, 8 }, first.Asset.Samples.ToArray());

            first.Dispose();
            second.Dispose();
            Assert.Equal(0, manager.LoadedAssetCount);
            manager.Dispose();
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(audioDir);
        }
    }

    private static byte[] BuildWav(
        short[] samples,
        int sampleRate,
        ushort channels,
        ushort formatTag = 1,
        ushort bitsPerSample = 16,
        bool includeExtraChunks = false)
    {
        using var stream = new MemoryStream();

        void WriteChunk(string id, byte[] payload)
        {
            stream.Write(Encoding.ASCII.GetBytes(id));
            Span<byte> size = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(size, (uint)payload.Length);
            stream.Write(size);
            stream.Write(payload);

            if ((payload.Length & 1) != 0)
            {
                stream.WriteByte(0);
            }
        }

        stream.Write(Encoding.ASCII.GetBytes("RIFF"));
        stream.Write(stackalloc byte[4]); // patched below
        stream.Write(Encoding.ASCII.GetBytes("WAVE"));

        if (includeExtraChunks)
        {
            WriteChunk("JUNK", [1, 2, 3]); // odd-sized payload exercises padding
        }

        var fmt = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(0, 2), formatTag);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(2, 2), channels);
        BinaryPrimitives.WriteUInt32LittleEndian(fmt.AsSpan(4, 4), (uint)sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(fmt.AsSpan(8, 4), (uint)(sampleRate * channels * (bitsPerSample / 8)));
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(12, 2), (ushort)(channels * (bitsPerSample / 8)));
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(14, 2), bitsPerSample);
        WriteChunk("fmt ", fmt);

        if (includeExtraChunks)
        {
            WriteChunk("LIST", Encoding.ASCII.GetBytes("INFO"));
        }

        var data = new byte[samples.Length * sizeof(short)];
        for (var index = 0; index < samples.Length; index++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(index * sizeof(short), sizeof(short)), samples[index]);
        }

        WriteChunk("data", data);

        var bytes = stream.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), (uint)(bytes.Length - 8));
        return bytes;
    }

    private static byte[] BuildWavWithoutFmt()
    {
        using var stream = new MemoryStream();
        stream.Write("RIFF"u8);
        stream.Write(new byte[4]);
        stream.Write("WAVE"u8);
        stream.Write("data"u8);
        stream.Write(BitConverter.GetBytes(4u));
        stream.Write(new byte[4]);
        var bytes = stream.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), (uint)(bytes.Length - 8));
        return bytes;
    }

    private static byte[] BuildWavWithoutData()
    {
        var wav = BuildWav([1], 44100, 1);
        // Trim the data chunk (8-byte header + 2-byte payload).
        var trimmed = wav[..^10];
        BinaryPrimitives.WriteUInt32LittleEndian(trimmed.AsSpan(4, 4), (uint)(trimmed.Length - 8));
        return trimmed;
    }

    private static byte[] BuildWavWithRawDataSize(int rawDataBytes, ushort channels)
    {
        using var stream = new MemoryStream();
        stream.Write("RIFF"u8);
        stream.Write(new byte[4]);
        stream.Write("WAVE"u8);

        var fmt = new byte[16];
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(0, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(2, 2), channels);
        BinaryPrimitives.WriteUInt32LittleEndian(fmt.AsSpan(4, 4), 44100);
        BinaryPrimitives.WriteUInt32LittleEndian(fmt.AsSpan(8, 4), (uint)(44100 * channels * 2));
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(12, 2), (ushort)(channels * 2));
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(14, 2), 16);
        stream.Write("fmt "u8);
        stream.Write(BitConverter.GetBytes(16u));
        stream.Write(fmt);
        stream.Write("data"u8);
        stream.Write(BitConverter.GetBytes((uint)rawDataBytes));
        stream.Write(new byte[rawDataBytes]);
        var bytes = stream.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), (uint)(bytes.Length - 8));
        return bytes;
    }
}
