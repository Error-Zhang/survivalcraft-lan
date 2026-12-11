using TemplatesDatabase;
using System.Collections.ObjectModel;

namespace Game;

/// <summary>
/// 保存模组的键盘、手柄和相机映射，并提供与原版设置合并的入口。
/// </summary>
internal sealed class ModInputMappingStore
{
    readonly Dictionary<string, ValuesDictionary> m_keyboard = new(StringComparer.Ordinal);
    readonly ReadOnlyDictionary<string, ValuesDictionary> m_keyboardView;
    public IReadOnlyDictionary<string, ValuesDictionary> Keyboard => m_keyboardView;

    readonly Dictionary<string, ValuesDictionary> m_gamepad = new(StringComparer.Ordinal);
    readonly ReadOnlyDictionary<string, ValuesDictionary> m_gamepadView;
    public IReadOnlyDictionary<string, ValuesDictionary> Gamepad => m_gamepadView;

    readonly Dictionary<string, ValuesDictionary> m_camera = new(StringComparer.Ordinal);
    readonly ReadOnlyDictionary<string, ValuesDictionary> m_cameraView;
    public IReadOnlyDictionary<string, ValuesDictionary> Camera => m_cameraView;

    public ModInputMappingStore() {
        m_keyboardView = new(m_keyboard);
        m_gamepadView = new(m_gamepad);
        m_cameraView = new(m_camera);
    }

    public void Clear()
    {
        m_keyboard.Clear();
        m_gamepad.Clear();
        m_camera.Clear();
    }

    public void Set(string packageName, ValuesDictionary keyboard, ValuesDictionary gamepad, ValuesDictionary camera)
    {
        m_keyboard[packageName] = keyboard;
        m_gamepad[packageName] = gamepad;
        m_camera[packageName] = camera;
    }

    public Dictionary<string, object> CombineKeyboard(IEnumerable<KeyValuePair<string, object>> baseSettings) =>
        CombineValues(baseSettings, m_keyboard.Values);

    public Dictionary<string, object> CombineGamepad(IEnumerable<KeyValuePair<string, object>> baseSettings) =>
        CombineValues(baseSettings, m_gamepad.Values);

    public Dictionary<string, int> CombineCamera(IEnumerable<KeyValuePair<string, object>> baseSettings)
    {
        Dictionary<string, int> combined = new(StringComparer.Ordinal);
        foreach ((string key, object value) in baseSettings)
        {
            combined.TryAdd(key, Convert.ToInt32(value));
        }

        foreach (ValuesDictionary settings in m_camera.Values)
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
