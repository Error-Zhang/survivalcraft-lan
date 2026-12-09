using Engine;

namespace Game;

/// <summary>
/// 模组设置编辑器能力注册表。
/// 配置只保存能力名，Widget 类型由客户端运行时注册。
/// </summary>
public static class ModSettingEditorRegistry {
    public const string Boolean = "boolean";
    public const string EnumDialog = "enum-dialog";
    public const string EnumSlider = "enum-slider";
    public const string Number = "number";
    public const string Text = "text";

    static readonly object s_sync = new();
    static readonly Dictionary<string, Func<IModSettingItemWidget>> s_factories = new(StringComparer.OrdinalIgnoreCase);

    static ModSettingEditorRegistry() {
        RegisterBuiltIns();
    }

    public static void Register(string capability, Func<IModSettingItemWidget> factory) {
        if (string.IsNullOrWhiteSpace(capability)) {
            throw new ArgumentException("编辑器能力名不能为空。", nameof(capability));
        }
        ArgumentNullException.ThrowIfNull(factory);
        lock (s_sync) {
            s_factories[capability.Trim()] = factory;
        }
    }

    public static bool IsRegistered(string capability) {
        if (string.IsNullOrWhiteSpace(capability)) {
            return false;
        }
        lock (s_sync) {
            return s_factories.ContainsKey(capability.Trim());
        }
    }

    public static IModSettingItemWidget Create(string capability) {
        if (string.IsNullOrWhiteSpace(capability)) {
            return null;
        }
        Func<IModSettingItemWidget> factory;
        lock (s_sync) {
            s_factories.TryGetValue(capability.Trim(), out factory);
        }
        return factory?.Invoke();
    }

    public static string GetDefaultCapability(Type valueType) {
        if (valueType == typeof(bool)) {
            return Boolean;
        }
        if (typeof(Enum).IsAssignableFrom(valueType)) {
            return EnumDialog;
        }
        if (IsNumeric(valueType)) {
            return Number;
        }
        if (valueType == typeof(string)) {
            return Text;
        }
        return null;
    }

    static void RegisterBuiltIns() {
        Register(Boolean, static () => new BoolButtonSettingWidget());
        Register(EnumDialog, static () => new EnumSelectionDialogSettingWidget());
        Register(EnumSlider, static () => new EnumSliderSettingWidget());
        Register(Number, static () => new NumberSliderSettingWidget());
        Register(Text, static () => new TextBoxSettingWidget());
    }

    static bool IsNumeric(Type type) => type == typeof(int)
        || type == typeof(long)
        || type == typeof(short)
        || type == typeof(byte)
        || type == typeof(uint)
        || type == typeof(ulong)
        || type == typeof(ushort)
        || type == typeof(sbyte)
        || type == typeof(float)
        || type == typeof(double)
        || type == typeof(decimal);
}
