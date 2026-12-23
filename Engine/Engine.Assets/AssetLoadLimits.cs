namespace Engine.Assets;

/// <summary>
/// Resource limits applied by asset loaders to guard against oversized or malicious files
/// (decompression bombs, unbounded record counts, excessive allocations). Immutable; pass a custom
/// instance to a loader constructor or static loader entry point to tighten or relax a limit.
/// </summary>
public sealed class AssetLoadLimits
{
    /// <summary>Default limits used when no explicit instance is supplied.</summary>
    public static AssetLoadLimits Default { get; } = new();

    /// <summary>Creates a validated set of asset loading limits.</summary>
    /// <param name="maxFileBytes">Maximum encoded file size in bytes. Defaults to 64 MiB.</param>
    /// <param name="maxImageDimension">Maximum image width or height in pixels. Defaults to 8192.</param>
    /// <param name="maxImagePixels">Maximum decoded image pixel count. Defaults to 33,554,432 (32 Mi pixels).</param>
    /// <param name="maxObjLines">Maximum number of text lines in an OBJ source. Defaults to 1,000,000.</param>
    /// <param name="maxObjLineLength">Maximum length of one OBJ line in characters. Defaults to 65,536.</param>
    /// <param name="maxObjFaceCorners">Maximum corners in a single OBJ face. Defaults to 65,535.</param>
    /// <param name="maxObjPositions">Maximum OBJ <c>v</c> records. Defaults to 1,000,000.</param>
    /// <param name="maxObjTexCoords">Maximum OBJ <c>vt</c> records. Defaults to 1,000,000.</param>
    /// <param name="maxObjNormals">Maximum OBJ <c>vn</c> records. Defaults to 1,000,000.</param>
    /// <param name="maxAudioSamples">Maximum total PCM16 samples decoded from one WAV file. Defaults to 33,554,432.</param>
    /// <param name="maxAudioSampleRate">Maximum WAV sample rate in frames per second. Defaults to 192,000.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any limit is not positive.</exception>
    public AssetLoadLimits(
        int maxFileBytes = 64 * 1024 * 1024,
        int maxImageDimension = 8192,
        long maxImagePixels = 33_554_432,
        int maxObjLines = 1_000_000,
        int maxObjLineLength = 65_536,
        int maxObjFaceCorners = 65_535,
        int maxObjPositions = 1_000_000,
        int maxObjTexCoords = 1_000_000,
        int maxObjNormals = 1_000_000,
        int maxAudioSamples = 33_554_432,
        int maxAudioSampleRate = 192_000)
    {
        Positive(maxFileBytes, nameof(maxFileBytes));
        Positive(maxImageDimension, nameof(maxImageDimension));
        Positive(maxImagePixels, nameof(maxImagePixels));
        Positive(maxObjLines, nameof(maxObjLines));
        Positive(maxObjLineLength, nameof(maxObjLineLength));
        Positive(maxObjFaceCorners, nameof(maxObjFaceCorners));
        Positive(maxObjPositions, nameof(maxObjPositions));
        Positive(maxObjTexCoords, nameof(maxObjTexCoords));
        Positive(maxObjNormals, nameof(maxObjNormals));
        Positive(maxAudioSamples, nameof(maxAudioSamples));
        Positive(maxAudioSampleRate, nameof(maxAudioSampleRate));

        MaxFileBytes = maxFileBytes;
        MaxImageDimension = maxImageDimension;
        MaxImagePixels = maxImagePixels;
        MaxObjLines = maxObjLines;
        MaxObjLineLength = maxObjLineLength;
        MaxObjFaceCorners = maxObjFaceCorners;
        MaxObjPositions = maxObjPositions;
        MaxObjTexCoords = maxObjTexCoords;
        MaxObjNormals = maxObjNormals;
        MaxAudioSamples = maxAudioSamples;
        MaxAudioSampleRate = maxAudioSampleRate;
    }

    /// <summary>Gets the maximum encoded file size in bytes.</summary>
    public int MaxFileBytes { get; }

    /// <summary>Gets the maximum image width or height in pixels.</summary>
    public int MaxImageDimension { get; }

    /// <summary>Gets the maximum decoded image pixel count.</summary>
    public long MaxImagePixels { get; }

    /// <summary>Gets the maximum number of text lines in an OBJ source.</summary>
    public int MaxObjLines { get; }

    /// <summary>Gets the maximum length of one OBJ line in characters.</summary>
    public int MaxObjLineLength { get; }

    /// <summary>Gets the maximum number of corners in a single OBJ face.</summary>
    public int MaxObjFaceCorners { get; }

    /// <summary>Gets the maximum number of OBJ position records.</summary>
    public int MaxObjPositions { get; }

    /// <summary>Gets the maximum number of OBJ texture-coordinate records.</summary>
    public int MaxObjTexCoords { get; }

    /// <summary>Gets the maximum number of OBJ normal records.</summary>
    public int MaxObjNormals { get; }

    /// <summary>Gets the maximum number of PCM16 samples decoded from one WAV file.</summary>
    public int MaxAudioSamples { get; }

    /// <summary>Gets the maximum WAV sample rate in frames per second.</summary>
    public int MaxAudioSampleRate { get; }

    private static void Positive(int value, string paramName)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Limit must be greater than zero.");
        }
    }

    private static void Positive(long value, string paramName)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "Limit must be greater than zero.");
        }
    }
}
