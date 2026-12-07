namespace Engine.Input;

public interface IKeyboardBackend : IDisposable {
    void Initialize() { }

    // 在游戏线程调用。后端通过 Keyboard.ProcessKeyDown 等方法提交事件。
    void Poll();
}

public interface ISoftwareKeyboardBackend {
    bool CanShow => true;

    void Show(string title, string description, string defaultText, bool passwordMode, Action<string> enter, Action cancel);
}
