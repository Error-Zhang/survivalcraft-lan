namespace Game;

internal interface IDebugMultiplayerHost {
    void Start(string worldDirectory, Action hostReady);
    void SignalReady();
}

public static partial class Program {
    internal static IDebugMultiplayerHost DebugMultiplayerHost { get; set; }

    public static bool IsDebugMultiplayerHost =>
        DebugMultiplayerHost != null && StartupParameters.ContainsKey("debug-host");

    public static bool IsDebugMultiplayerClient =>
        DebugMultiplayerHost != null && StartupParameters.ContainsKey("debug-multiplayer");

    public static bool DebugMultiplayerPlayerCreationStarted { get; private set; }

    public static bool BeginDebugMultiplayerPlayerCreation() {
        if (!IsDebugMultiplayerClient || DebugMultiplayerPlayerCreationStarted) {
            return false;
        }

        DebugMultiplayerPlayerCreationStarted = true;
        return true;
    }

    public static void StartDebugMultiplayerHost(string worldDirectory, Action hostReady) {
        if (IsDebugMultiplayerClient) {
            DebugMultiplayerHost.Start(worldDirectory, hostReady);
        }
    }

    public static void SignalDebugMultiplayerHostReady() {
        if (IsDebugMultiplayerHost) {
            DebugMultiplayerHost.SignalReady();
        }
    }
}
