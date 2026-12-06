using System.Runtime.InteropServices;
using Engine.Media;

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

    void CreateBuffer(ReadOnlySpan<byte> bytes) {
        uint buffer = Mixer.Device.GenBuffer();
        try {
            if (Mixer.CheckALError() != OpenAlError.NoError || buffer == 0) {
                throw new InvalidOperationException("Unable to allocate an audio buffer.");
            }
            Mixer.Device.SetBufferData(buffer, bytes, ChannelsCount, SamplingFrequency);
            if (Mixer.CheckALError() != 0) {
                throw new InvalidOperationException("Unable to upload PCM data.");
            }
        }
        catch {
            if (buffer != 0) {
                Mixer.Device.DeleteBuffer(buffer);
            }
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
            m_isDisposed = true;
            if (Handle != 0) {
                uint handle = Handle;
                Handle = 0;
                Mixer.Unregister(this);
                Mixer.Device.DeleteBuffer(handle);
                Mixer.CheckALError();
            }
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