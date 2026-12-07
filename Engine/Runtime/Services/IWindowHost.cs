namespace Engine;

public interface IWindowHost {
    WindowMetrics Metrics { get; }
    void SetLogicalSize(Point2 size);
    nint Handle { get; }
    bool CanSetTitle { get; }
    string Title { get; set; }
    Point2 ScreenSize { get; }
    Point2 Position { get; set; }
    WindowMode Mode { get; set; }
    bool IsWindowModeManagedByHost => false;
    int PresentationInterval { get; set; }
    bool SupportsPresentationInterval(int interval) => true;
    int ScreenRefreshRate { get; }

    // 有些输入后端已将坐标转换为物理像素。
    float GetInputScale(WindowMetrics metrics) => 1f;
    void ReadInput() { }

    void Run(int width, int height, WindowMode mode, string title, Window.HostCallbacks callbacks);
    void Close(bool restart);
}
