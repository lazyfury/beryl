using Silk.NET.OpenAL;

namespace Engine.Audio.OpenAL;

/// <summary>
/// OpenAL implementation of <see cref="IAudioDevice"/> backed by <c>Silk.NET.OpenAL</c>. Requires a
/// native OpenAL runtime at initialization time (macOS ships OpenAL.framework; Windows/Linux require
/// an OpenAL runtime such as OpenAL Soft). All members must be called on the owning thread.
/// </summary>
public sealed unsafe class OpenALAudioDevice : IAudioDevice
{
    private AL? _al;
    private ALContext? _alc;
    private Device* _device;
    private Context* _context;
    private AudioDeviceInfo? _info;
    private bool _initialized;
    private bool _disposed;

    /// <inheritdoc />
    public bool IsInitialized => _initialized;

    /// <inheritdoc />
    public AudioDeviceInfo Info =>
        _info ?? throw new InvalidOperationException("The audio device has not been initialized.");

    /// <inheritdoc />
    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_initialized)
        {
            throw new InvalidOperationException("The audio device has already been initialized.");
        }

        AL? al = null;
        ALContext? alc = null;
        Device* device = null;
        Context* context = null;

        try
        {
            al = AL.GetApi();
            alc = ALContext.GetApi();

            device = alc.OpenDevice(null);
            if (device == null)
            {
                throw new AudioException(
                    "Failed to open the default OpenAL audio device. A native OpenAL runtime/device is required.");
            }

            context = alc.CreateContext(device, null);
            if (context == null)
            {
                throw new AudioException("Failed to create an OpenAL context for the default audio device.");
            }

            if (!alc.MakeContextCurrent(context))
            {
                throw new AudioException("Failed to make the OpenAL context current.");
            }

            CheckError(al, "initialize context");

            var info = new AudioDeviceInfo
            {
                Backend = "OpenAL",
                Version = al.GetStateProperty(StateString.Version) ?? string.Empty,
                Vendor = al.GetStateProperty(StateString.Vendor) ?? string.Empty,
                Renderer = al.GetStateProperty(StateString.Renderer) ?? string.Empty,
            };

            _al = al;
            _alc = alc;
            _device = device;
            _context = context;
            _info = info;
            _initialized = true;
        }
        catch (Exception exception)
        {
            if (context != null)
            {
                try
                {
                    alc?.MakeContextCurrent(null);
                    alc?.DestroyContext(context);
                }
                catch
                {
                    // Best-effort cleanup of partially initialized native state.
                }
            }

            if (device != null)
            {
                try
                {
                    alc?.CloseDevice(device);
                }
                catch
                {
                    // Best-effort cleanup of partially initialized native state.
                }
            }

            al?.Dispose();
            alc?.Dispose();

            if (exception is AudioException)
            {
                throw;
            }

            throw new AudioException("Failed to initialize the OpenAL audio backend.", exception);
        }
    }

    /// <inheritdoc />
    public IAudioSource CreateSource(AudioClip clip)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(clip);

        var al = GetApi();
        return OpenALAudioSource.Create(this, al, clip);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _initialized = false;

        var al = _al;
        var alc = _alc;
        var context = _context;
        var device = _device;

        _al = null;
        _alc = null;
        _context = null;
        _device = null;
        _info = null;

        if (alc is not null)
        {
            if (context != null)
            {
                alc.MakeContextCurrent(null);
                alc.DestroyContext(context);
            }

            if (device != null)
            {
                alc.CloseDevice(device);
            }
        }

        al?.Dispose();
        alc?.Dispose();
    }

    internal AL GetApi()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_initialized || _al is null)
        {
            throw new InvalidOperationException("The audio device must be initialized before use.");
        }

        return _al;
    }

    internal bool TryGetApi(out AL? al)
    {
        if (_disposed || !_initialized)
        {
            al = null;
            return false;
        }

        al = _al;
        return al is not null;
    }

    internal static void CheckError(AL al, string operation)
    {
        var error = al.GetError();

        if (error != AudioError.NoError)
        {
            throw new AudioException($"OpenAL error '{error}' while attempting to {operation}.");
        }
    }
}
