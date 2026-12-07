namespace Game;

public interface IGameScreenshotPublisher {
    bool IsSupported { get; }
    string OutputDirectory { get; }

    // 游戏已完成保存并关闭文件。
    void Publish(string path);
}

public static class GamePlatformUi {
    public static IGameScreenshotPublisher ScreenshotPublisher { get; set; }
    public static Action<Action> ConfirmLoadingExit { get; set; }
}
