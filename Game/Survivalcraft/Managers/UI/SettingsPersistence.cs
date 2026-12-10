using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Engine;
using TemplatesDatabase;
using XmlUtilities;

namespace Game;

/// <summary>
/// 负责原生设置文件和模组配置的持久化，避免 SettingsManager 同时承担配置状态与文件格式处理。
/// </summary>
internal static class SettingsPersistence {
    static readonly Lock s_saveLock = new();
    static readonly PropertyInfo[] s_persistedProperties = DiscoverPersistedProperties();
    static readonly IReadOnlyDictionary<string, PropertyInfo> s_propertiesByName =
        s_persistedProperties.ToDictionary(property => property.Name, StringComparer.Ordinal);

    public static bool Load() {
        ModsManager.LoadConfigs();
        try {
            if (!Storage.FileExists(ModsManager.SettingPath)) {
                return false;
            }

            using (Stream stream = Storage.OpenFile(ModsManager.SettingPath, OpenFileMode.Read)) {
                XElement element = XmlUtils.LoadXmlFromStream(stream, null, true);
                LoadSettingsElement(element);
            }

            if (!LanguageControl.TryGet(out string info, SettingsManager.fName, "4")) {
                info = "Loaded settings.";
            }
            Log.Information(info);
            return true;
        }
        catch (Exception error) {
            if (!LanguageControl.TryGet(out string message, SettingsManager.fName, "5")) {
                message = "Loading settings failed.";
            }
            ExceptionManager.ReportExceptionToUser(message, error);
            return false;
        }
    }

    public static void Save() {
        if (!s_saveLock.TryEnter(0)) {
            return;
        }

        try {
            try {
                ModsManager.SaveConfigs();
                ModSettingsManager.SaveModSettings();
            }
            catch (Exception) {
                // 模组设置失败时仍然保存原生设置。
            }

            ValuesDictionary values = new();
            XElement element = new("Settings");
            foreach (PropertyInfo property in s_persistedProperties) {
                try {
                    values.SetValue(property.Name, property.GetValue(null));
                }
                catch (Exception error) {
                    if (!LanguageControl.TryGet(out string message, SettingsManager.fName, "6")) {
                        message = "Setting \"{0}\" could not be saved. Reason: {1}";
                    }
                    Log.Warning(string.Format(message, property.Name, error));
                }
            }

            values.Save(element);
            if (!Storage.DirectoryExists(ModsManager.DocPath)) {
                Storage.CreateDirectory(ModsManager.DocPath);
            }
            using (Stream stream = Storage.OpenFile(ModsManager.SettingPath, OpenFileMode.Create)) {
                XmlUtils.SaveXmlToStream(element, stream, Encoding.UTF8, true);
            }

            if (!LanguageControl.TryGet(out string info, SettingsManager.fName, "7")) {
                info = "Saved settings.";
            }
            Log.Information(info);
        }
        catch (Exception error) {
            if (!LanguageControl.TryGet(out string message, SettingsManager.fName, "8")) {
                message = "Saving settings failed.";
            }
            ExceptionManager.ReportExceptionToUser(message, error);
        }
        finally {
            s_saveLock.Exit();
        }
    }

    static void LoadNativeSettings(XElement element) {
        ValuesDictionary values = new();
        values.ApplyOverrides(element);
        foreach (string name in values.Keys) {
            try {
                if (!s_propertiesByName.TryGetValue(name, out PropertyInfo property)) {
                    continue;
                }

                object value = values.GetValue<object>(name);
                if (property.PropertyType == typeof(ValuesDictionary) && value is ValuesDictionary overrides) {
                    ((ValuesDictionary)property.GetValue(null)).ApplyOverrides(overrides);
                }
                else {
                    property.SetValue(null, value);
                }
            }
            catch (Exception error) {
                if (!LanguageControl.TryGet(out string message, SettingsManager.fName, "3")) {
                    message = "Setting \"{0}\" could not be loaded. Reason: {1}";
                }
                Log.Warning(string.Format(message, name, error));
            }
        }
    }

    /// <summary>
    /// 读取设置文档中的配置或原生设置。
    /// 旧版把包含 Configs 子节点的 Settings 根节点直接交给配置解析器，导致内嵌配置被静默忽略。
    /// </summary>
    internal static void LoadSettingsElement(XElement element) {
        ArgumentNullException.ThrowIfNull(element);
        if (element.Name == "Configs") {
            ModsManager.LoadConfigsFromXml(element);
            return;
        }

        if (element.Element("Configs") is XElement configs) {
            ModsManager.LoadConfigsFromXml(configs);
            XElement nativeSettings = new(
                element.Name,
                element.Attributes(),
                element.Elements()
                    .Where(child => child.Name != "Configs")
                    .Select(child => new XElement(child)));
            if (nativeSettings.Elements().Any()) {
                LoadNativeSettings(nativeSettings);
            }
            return;
        }

        LoadNativeSettings(element);
    }

    static PropertyInfo[] DiscoverPersistedProperties() => typeof(SettingsManager)
        .GetRuntimeProperties()
        .Where(property => property.GetMethod?.IsStatic == true
            && property.GetMethod.IsPublic
            && property.SetMethod?.IsStatic == true
            && property.SetMethod.IsPublic)
        .ToArray();
}
