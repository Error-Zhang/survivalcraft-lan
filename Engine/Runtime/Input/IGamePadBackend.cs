namespace Engine.Input;

public interface IGamePadBackend : IDisposable {
    void Initialize() { }

    // 在游戏线程读取设备状态。
    void Poll(GamePad.InputSink input);
}
