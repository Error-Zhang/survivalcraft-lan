using TemplatesDatabase;

namespace Game;

/// <summary>
/// 保存模组的键盘、手柄和相机映射，并提供与原版设置合并的入口。
/// </summary>
internal sealed class ModInputMappingStore
{
    public Dictionary<string, ValuesDictionary> Keyboard { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, ValuesDictionary> Gamepad { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, ValuesDictionary> Camera { get; } = new(StringComparer.Ordinal);

    public void Clear()
    {
        Keyboard.Clear();
        Gamepad.Clear();
        Camera.Clear();
    }

    public void Set(string packageName, ValuesDictionary keyboard, ValuesDictionary gamepad, ValuesDictionary camera)
    {
        Keyboard[packageName] = keyboard;
        Gamepad[packageName] = gamepad;
        Camera[packageName] = camera;
    }

    public Dictionary<string, object> CombineKeyboard(IEnumerable<KeyValuePair<string, object>> baseSettings) =>
        CombineValues(baseSettings, Keyboard.Values);

    public Dictionary<string, object> CombineGamepad(IEnumerable<KeyValuePair<string, object>> baseSettings) =>
        CombineValues(baseSettings, Gamepad.Values);

    public Dictionary<string, int> CombineCamera(IEnumerable<KeyValuePair<string, object>> baseSettings)
    {
        Dictionary<string, int> combined = new(StringComparer.Ordinal);
        foreach ((string key, object value) in baseSettings)
        {
            combined.TryAdd(key, Convert.ToInt32(value));
        }

        foreach (ValuesDictionary settings in Camera.Values)
        {
            foreach ((string key, object value) in settings)
            {
                combined.TryAdd(key, Convert.ToInt32(value));
            }
        }

        return combined;
    }

    static Dictionary<string, object> CombineValues(
        IEnumerable<KeyValuePair<string, object>> baseSettings,
        IEnumerable<ValuesDictionary> modSettings)
    {
        Dictionary<string, object> combined = new(StringComparer.Ordinal);
        foreach ((string key, object value) in baseSettings)
        {
            combined.TryAdd(key, value);
        }

        foreach (ValuesDictionary settings in modSettings)
        {
            foreach ((string key, object value) in settings)
            {
                combined.TryAdd(key, value);
            }
        }

        return combined;
    }
}
