namespace Engine.Input;

public interface IMouseBackend : IDisposable {
    void Initialize() { }

    // 在游戏线程读取设备状态。
    void Poll(Mouse.InputSink input);

    void AfterFrame() { }
    void SetMousePosition(int x, int y) { }
    void SetCursorType(CursorType cursorType) { }
    void ReleaseCapture(Mouse.InputSink input) { }
}
