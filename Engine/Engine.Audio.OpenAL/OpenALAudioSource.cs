using Engine.Audio;
using Silk.NET.OpenAL;

namespace Engine.Audio.OpenAL;

/// <summary>
/// OpenAL playback source owning one OpenAL buffer (uploaded from the clip) and one OpenAL source.
/// Created by <see cref="OpenALAudioDevice"/>; must be disposed before the device.
/// </summary>
internal sealed unsafe class OpenALAudioSource : IAudioSource
{
    private readonly OpenALAudioDevice _device;
    private readonly uint _buffer;
    private readonly uint _source;
    private float _volume = 1f;
    private float _pitch = 1f;
    private bool _loop;
    private bool _disposed;

    private OpenALAudioSource(OpenALAudioDevice device, uint source, uint buffer)
    {
        _device = device;
        _source = source;
        _buffer = buffer;
    }

    internal static OpenALAudioSource Create(OpenALAudioDevice device, AL al, AudioClip clip)
    {
        var buffer = al.GenBuffer();

        if (buffer == 0)
        {
            throw new AudioException("Failed to create an OpenAL buffer.");
        }

        uint source = 0;

        try
        {
            var format = clip.ChannelCount == 1 ? BufferFormat.Mono16 : BufferFormat.Stereo16;

            fixed (short* samples = clip.Samples.Span)
            {
                al.BufferData(buffer, format, samples, clip.Samples.Length * sizeof(short), clip.SampleRate);
            }

            OpenALAudioDevice.CheckError(al, "upload audio buffer");

            source = al.GenSource();

            if (source == 0)
            {
                throw new AudioException("Failed to create an OpenAL source.");
            }

            al.SetSourceProperty(source, SourceInteger.Buffer, buffer);
            al.SetSourceProperty(source, SourceFloat.Gain, 1f);
            al.SetSourceProperty(source, SourceFloat.Pitch, 1f);
            al.SetSourceProperty(source, SourceBoolean.Looping, false);
            OpenALAudioDevice.CheckError(al, "configure audio source");

            return new OpenALAudioSource(device, source, buffer);
        }
        catch
        {
            if (source != 0)
            {
                al.DeleteSource(source);
            }

            al.DeleteBuffer(buffer);
            throw;
        }
    }

    /// <inheritdoc />
    public bool IsPlaying
    {
        get
        {
            var al = GetApi();
            al.GetSourceProperty(_source, GetSourceInteger.SourceState, out int state);
            OpenALAudioDevice.CheckError(al, "query source state");
            return state == (int)SourceState.Playing;
        }
    }

    /// <inheritdoc />
    public float Volume
    {
        get
        {
            ThrowIfDisposed();
            return _volume;
        }
        set
        {
            if (!float.IsFinite(value) || value < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Volume must be finite and non-negative.");
            }

            var al = GetApi();
            al.SetSourceProperty(_source, SourceFloat.Gain, value);
            OpenALAudioDevice.CheckError(al, "set volume");
            _volume = value;
        }
    }

    /// <inheritdoc />
    public float Pitch
    {
        get
        {
            ThrowIfDisposed();
            return _pitch;
        }
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Pitch must be finite and greater than zero.");
            }

            var al = GetApi();
            al.SetSourceProperty(_source, SourceFloat.Pitch, value);
            OpenALAudioDevice.CheckError(al, "set pitch");
            _pitch = value;
        }
    }

    /// <inheritdoc />
    public bool Loop
    {
        get
        {
            ThrowIfDisposed();
            return _loop;
        }
        set
        {
            var al = GetApi();
            al.SetSourceProperty(_source, SourceBoolean.Looping, value);
            OpenALAudioDevice.CheckError(al, "set looping");
            _loop = value;
        }
    }

    /// <inheritdoc />
    public void Play()
    {
        var al = GetApi();
        al.SourcePlay(_source);
        OpenALAudioDevice.CheckError(al, "play source");
    }

    /// <inheritdoc />
    public void Pause()
    {
        var al = GetApi();
        al.SourcePause(_source);
        OpenALAudioDevice.CheckError(al, "pause source");
    }

    /// <inheritdoc />
    public void Stop()
    {
        var al = GetApi();
        al.SourceStop(_source);
        OpenALAudioDevice.CheckError(al, "stop source");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (!_device.TryGetApi(out var al) || al is null)
        {
            // Device already disposed (context destroyed); nothing safe to call.
            return;
        }

        al.SourceStop(_source);
        al.SetSourceProperty(_source, SourceInteger.Buffer, 0u);
        al.DeleteSource(_source);
        al.DeleteBuffer(_buffer);
    }

    private AL GetApi()
    {
        ThrowIfDisposed();
        return _device.GetApi();
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
