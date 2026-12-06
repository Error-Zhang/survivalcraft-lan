namespace Engine.Platform;

public interface IClipboardBackend {
    string ReadText();
    void WriteText(string text);
}
