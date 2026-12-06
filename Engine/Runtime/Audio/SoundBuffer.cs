using System.Runtime.InteropServices;
using Engine.Media;
#if BROWSER
using BufferFormat = Engine.Browser.AL.BufferFormat;
#else
using Silk.NET.OpenAL;
#endif

namespace Engine.Audio;

public class SoundBuffer : IDisposable {
    bool m_isDisposed;
    int m_useCount;

    internal uint Handle { get; private set; }
    public int ChannelsCount { get; }
    public int SamplingFrequency { get; }
    public int SamplesCount { get; }
    public int UseCount => m_useCount;

    public SoundBuffer(byte[] data, int startIndex, int itemsCount, int channelsCount, int samplingFrequency)
        : this(GetData(data, startIndex, itemsCount), channelsCount, samplingFrequency) { }

    public SoundBuffer(short[] data, int startIndex, int itemsCount, int channelsCount, int samplingFrequency)
        : this(MemoryMarshal.AsBytes(GetData(data, startIndex, itemsCount)), channelsCount, samplingFrequency) { }

    public SoundBuffer(Stream stream, int bytesCount, int channelsCount, int samplingFrequency)
        : this(ReadData(stream, bytesCount, channelsCount, samplingFrequency), channelsCount, samplingFrequency) { }

    SoundBuffer(ReadOnlySpan<byte> bytes, int channelsCount, int samplingFrequency) {
        SamplesCount = ValidatePcm(bytes.Length, channelsCount, samplingFrequency);
        ChannelsCount = channelsCount;
        SamplingFrequency = samplingFrequency;
        lock (Mixer.Sync) {
            if (Mixer.CanCreateResources) {
                CreateBuffer(bytes);
                Mixer.Register(this);
            }
        }
    }

    static ReadOnlySpan<T> GetData<T>(T[] data, int startIndex, int itemsCount) {
        ArgumentNullException.ThrowIfNull(data);
        return data.AsSpan(startIndex, itemsCount);
    }

    static ReadOnlySpan<byte> ReadData(Stream stream, int bytesCount, int channelsCount, int samplingFrequency) {
        ArgumentNullException.ThrowIfNull(stream);
        ValidatePcm(bytesCount, channelsCount, samplingFrequency);
        byte[] data = new byte[bytesCount];
        stream.ReadExactly(data);
        return data;
    }

    static int ValidatePcm(int bytesCount, int channelsCount, int samplingFrequency) {
        ValidateAudioFormat(channelsCount, samplingFrequency);
        int frameSize = channelsCount * sizeof(short);
        if (bytesCount <= 0 || bytesCount % frameSize != 0) {
            throw new ArgumentException("PCM data must contain whole, nonempty sample frames.", nameof(bytesCount));
        }
        return bytesCount / frameSize;
    }

    internal static void ValidateAudioFormat(int channelsCount, int samplingFrequency) {
        if (channelsCount is < 1 or > 2) {
            throw new ArgumentOutOfRangeException(nameof(channelsCount));
        }
        if (samplingFrequency is < 8000 or > 192000) {
            throw new ArgumentOutOfRangeException(nameof(samplingFrequency));
        }
    }

    unsafe void CreateBuffer(ReadOnlySpan<byte> bytes) {
        uint buffer = Mixer.AL.GenBuffer();
        if (Mixer.CheckALError() != 0 || buffer == 0) {
            throw new InvalidOperationException("Unable to allocate an audio buffer.");
        }
        try {
            fixed (byte* data = bytes) {
                Mixer.AL.BufferData(
                    buffer, ChannelsCount == 1 ? BufferFormat.Mono16 : BufferFormat.Stereo16, data, bytes.Length, SamplingFrequency);
            }
            if (Mixer.CheckALError() != 0) {
                throw new InvalidOperationException("Unable to upload PCM data.");
            }
        }
        catch {
            Mixer.AL.DeleteBuffer(buffer);
            throw;
        }
        Handle = buffer;
    }

    internal void Acquire() {
        ObjectDisposedException.ThrowIf(m_isDisposed, this);
        m_useCount++;
    }

    internal void Release() {
        lock (Mixer.Sync) {
            m_useCount--;
        }
    }

    public void Dispose() {
        lock (Mixer.Sync) {
            if (m_useCount != 0) {
                throw new InvalidOperationException("无法释放仍在使用的音频缓冲区。");
            }
            if (Handle != 0) {
                Mixer.AL.DeleteBuffer(Handle);
                Mixer.CheckALError();
                Mixer.Unregister(this);
                Handle = 0;
            }
            m_isDisposed = true;
        }
    }

    public static SoundBuffer Load(SoundData soundData) => new(
        soundData.Data,
        0,
        soundData.Data.Length,
        soundData.ChannelsCount,
        soundData.SamplingFrequency
    );

    public static SoundBuffer Load(Stream stream, SoundFileFormat format) => Load(SoundData.Load(stream, format));
    public static SoundBuffer Load(string fileName, SoundFileFormat format) => Load(SoundData.Load(fileName, format));
    public static SoundBuffer Load(Stream stream) => Load(SoundData.Load(stream));
    public static SoundBuffer Load(string fileName) => Load(SoundData.Load(fileName));
}

