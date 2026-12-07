namespace Game;

public sealed class JintScriptRuntime : IGameScriptRuntime {
    public ModLoader CreateLoader() => new JsModLoader();

    public void Initialize() {
        JsInterface.Initiate();
        ModsManager.ModListAllDo(static mod => mod.LoadJs());
        JsInterface.RegisterEvent();
    }

    public void Execute(string source) => JsInterface.Execute(source);

    public void Update() => JsInterface.Update();

    public Dialog CreateConsole() => new RunJsDialog();
}
