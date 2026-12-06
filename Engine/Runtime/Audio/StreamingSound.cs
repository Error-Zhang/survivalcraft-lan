using Engine.Media;

namespace Engine.Audio;

public class StreamingSound : BaseSound {
    const int BufferCount = 3;
    readonly TimeSpan m_pollInterval;
    readonly int m_blockSize;
    readonly uint[] m_buffers = new uint[BufferCount];
    readonly uint[] m_freeBuffers = new uint[BufferCount];
    byte[] m_samples;
    int m_freeCount;
    bool m_pumpRunning;
    bool m_endOfData;

    public StreamingSource StreamingSource { get; }

    public StreamingSound(StreamingSource streamingSource,
        float volume = 1f,
        float pitch = 1f,
        float pan = 0f,
        bool isLooped = false,
        bool disposeOnStop = false,
        float bufferDuration = 0.3f)
        : base((streamingSource ?? throw new ArgumentNullException(nameof(streamingSource))).ChannelsCount, streamingSource.SamplingFrequency) {
        SoundBuffer.ValidateAudioFormat(ChannelsCount, SamplingFrequency);
        if (!float.IsFinite(bufferDuration)) {
            throw new ArgumentOutOfRangeException(nameof(bufferDuration));
        }
        float duration = Math.Clamp(bufferDuration, 0.01f, 10f);
        m_blockSize = ChannelsCount * sizeof(short) * (int)(SamplingFrequency * duration / BufferCount);
        m_pollInterval = TimeSpan.FromMilliseconds(Math.Clamp((int)(500f * duration / BufferCount), 1, 100));
        StreamingSource = streamingSource;
        lock (Mixer.Sync) {
            try {
                InitializeSource(volume, pitch, pan, isLooped, disposeOnStop, createSource: true);
                Mixer.Register(this);
            }
            catch {
                Dispose();
                throw;
            }
        }
    }

    internal override void InternalPlay() {
        if (m_samples != null && m_freeCount < BufferCount) {
            Mixer.Device.SourcePlay(Source);
            RequireAudioSuccess();
        }
        if (!m_pumpRunning) {
            m_pumpRunning = true;
            _ = Task.Run(PumpAsync);
        }
    }

    internal override void InternalStop() {
        ClearQueue();
        StreamingSource.Position = 0L;
        m_endOfData = false;
    }

    internal override void InternalDispose() {
        try {
            base.InternalDispose();
        }
        finally {
            try {
                for (int i = 0; i < m_buffers.Length; i++) {
                    uint buffer = m_buffers[i];
                    if (buffer == 0) {
                        continue;
                    }
                    m_buffers[i] = 0;
                    try {
                        Mixer.Device.DeleteBuffer(buffer);
                    }
                    catch (Exception exception) {
                        Log.Error(exception);
                    }
                }
                Mixer.CheckALError();
            }
            finally {
                m_samples = null;
                StreamingSource.Dispose();
            }
        }
    }

    async Task PumpAsync() {
        using PeriodicTimer timer = new(m_pollInterval);
        do {
            lock (Sync) {
                if (State != SoundState.Playing) {
                    m_pumpRunning = false;
                    return;
                }
                try {
                    Pump();
                }
                catch (Exception exception) {
                    m_pumpRunning = false;
                    try {
                        Dispose();
                    }
                    catch (Exception disposeException) {
                        Log.Error(disposeException);
                    }
                    Log.Error(exception);
                    return;
                }
            }
        }
        while (await timer.WaitForNextTickAsync().ConfigureAwait(false));
    }

    void Pump() {
        if (m_samples == null) {
            m_samples = new byte[m_blockSize];
            for (int i = 0; i < BufferCount; i++) {
                uint buffer = Mixer.Device.GenBuffer();
                m_buffers[i] = buffer;
                RequireAudioSuccess();
                if (buffer == 0) {
                    throw new InvalidOperationException("Unable to allocate a streaming audio buffer.");
                }
                m_freeBuffers[m_freeCount++] = buffer;
            }
        }

        int processed = Mixer.Device.GetProcessedBufferCount(Source);
        RequireAudioSuccess();
        for (int i = 0; i < processed; i++) {
            uint buffer = Mixer.Device.UnqueueBuffer(Source);
            RequireAudioSuccess();
            m_freeBuffers[m_freeCount++] = buffer;
        }

        while (m_freeCount > 0 && !m_endOfData) {
            int bytes = ReadSamples();
            m_endOfData = bytes < m_samples.Length;
            if (bytes == 0) {
                break;
            }
            uint buffer = m_freeBuffers[--m_freeCount];
            Mixer.Device.SetBufferData(buffer, m_samples.AsSpan(0, bytes), ChannelsCount, SamplingFrequency);
            RequireAudioSuccess();
            Mixer.Device.QueueBuffer(Source, buffer);
            RequireAudioSuccess();
        }

        if (m_freeCount == BufferCount) {
            if (m_endOfData) {
                Stop();
            }
            return;
        }

        OpenAlSourceState sourceState = Mixer.Device.GetSourceState(Source);
        RequireAudioSuccess();
        if (sourceState != OpenAlSourceState.Playing) {
            Mixer.Device.SourcePlay(Source);
            RequireAudioSuccess();
        }
    }

    int ReadSamples() {
        int bytesRead = 0;
        bool canRewind = IsLooped;
        while (bytesRead < m_samples.Length) {
            int count = StreamingSource.Read(m_samples, bytesRead, m_samples.Length - bytesRead);
            if ((uint)count > (uint)(m_samples.Length - bytesRead)) {
                throw new InvalidDataException("The streaming decoder returned an invalid byte count.");
            }
            if (count > 0) {
                bytesRead += count;
                canRewind = IsLooped;
            }
            else if (canRewind) {
                // 如果回到流开头仍没有数据，只能结束，避免空流反复回绕。
                StreamingSource.Position = 0L;
                canRewind = false;
            }
            else {
                break;
            }
        }
        if (bytesRead % (ChannelsCount * sizeof(short)) != 0) {
            throw new InvalidDataException("The streaming decoder returned a partial PCM frame.");
        }
        return bytesRead;
    }

    void ClearQueue() {
        Mixer.Device.SourceStop(Source);
        Mixer.Device.SetSourceBuffer(Source, 0);
        RequireAudioSuccess();
        if (m_samples != null) {
            m_buffers.CopyTo(m_freeBuffers, 0);
            m_freeCount = BufferCount;
        }
    }

    static void RequireAudioSuccess() {
        if (Mixer.CheckALError() != 0) {
            throw new InvalidOperationException("OpenAL streaming playback failed.");
        }
    }
}