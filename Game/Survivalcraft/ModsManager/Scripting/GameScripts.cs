namespace Game;

public interface IGameScriptRuntime {
    ModLoader CreateLoader();
    void Initialize();
    void Execute(string source);
    void Update();
    Dialog CreateConsole();
}

public static class GameScripts {
    public static IGameScriptRuntime Runtime { get; set; }
}
