namespace Engine.Platform;

public interface IWebBrowserLauncher {
    void Open(Uri address);

    // 只有提供站内页面的宿主才处理显式的相对路径。
    bool TryOpenRelative(string path) => false;
}
