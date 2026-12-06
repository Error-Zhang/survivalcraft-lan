namespace Engine.Audio;

public enum OpenAlError {
    NoError = 0,
    InvalidName = 0xA001,
    InvalidEnum = 0xA002,
    InvalidValue = 0xA003,
    InvalidOperation = 0xA004,
    OutOfMemory = 0xA005
}

public enum OpenAlSourceState {
    Initial = 0x1011,
    Playing = 0x1012,
    Paused = 0x1013,
    Stopped = 0x1014
}

public enum OpenAlSourceFloat {
    Pitch = 0x1003,
    Gain = 0x100A
}

public interface IOpenAlDevice : IDisposable {
    void DisableDistanceModel();
    void SetListenerGain(float gain);
    OpenAlError GetError();
    uint GenSource();
    void DeleteSource(uint source);
    void SetSourceProperty(uint source, OpenAlSourceFloat property, float value);
    void SetSourcePosition(uint source, float x, float y, float z);
    void SetSourceBuffer(uint source, uint buffer);
    void SetSourceLooping(uint source, bool looping);
    OpenAlSourceState GetSourceState(uint source);
    int GetProcessedBufferCount(uint source);
    void SourcePlay(uint source);
    void SourcePause(uint source);
    void SourceStop(uint source);
    void SourceRewind(uint source);
    uint GenBuffer();
    void DeleteBuffer(uint buffer);
    // 调用返回前，后端必须完成 PCM 数据的读取。
    void SetBufferData(uint buffer, ReadOnlySpan<byte> samples, int channels, int frequency);
    void QueueBuffer(uint source, uint buffer);
    uint UnqueueBuffer(uint source);
}