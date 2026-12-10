using System.Reflection;

namespace Game;

/// <summary>
/// SettingsManager 可持久化属性的不可变 schema。
/// 属性发现和名称索引只在进程启动时执行，文件格式层不再直接负责反射扫描。
/// </summary>
internal sealed class SettingsSchema
{
    readonly IReadOnlyDictionary<string, Setting> m_settingsByName;

    SettingsSchema(IReadOnlyList<Setting> settings)
    {
        Settings = settings;
        m_settingsByName = settings.ToDictionary(setting => setting.Name, StringComparer.Ordinal);
    }

    public IReadOnlyList<Setting> Settings { get; }

    public bool TryGet(string name, out Setting setting) => m_settingsByName.TryGetValue(name, out setting);

    public static SettingsSchema Create()
    {
        Setting[] settings = typeof(SettingsManager)
            .GetRuntimeProperties()
            .Where(property => property.GetMethod?.IsStatic == true
                && property.GetMethod.IsPublic
                && property.SetMethod?.IsStatic == true
                && property.SetMethod.IsPublic)
            .Select(property => new Setting(property))
            .ToArray();
        return new(settings);
    }

    internal sealed class Setting(PropertyInfo property)
    {
        public string Name { get; } = property.Name;

        public Type ValueType { get; } = property.PropertyType;

        public object GetValue() => property.GetValue(null);

        public void SetValue(object value) => property.SetValue(null, value);
    }
}
