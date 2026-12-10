using System.Text.Json;
using Engine;
using Engine.Serialization;
using Survivalcraft.Mods.Contracts.Settings;

namespace Game {
    /// <summary>
    /// JSON → 设置描述符。容错：缺字段/解析失败降级 + Log，不禁用模组。
    /// 类型/值转换薄封装，复用 HumanReadableConverter，不重写转换逻辑。
    /// </summary>
    public static class ModSettingsParser {
        /// <summary>解析顶层 Settings 数组并转换为客户端运行时描述符。失败返回空列表。</summary>
        public static List<RuntimeModSettingPage> ParseSettings(JsonElement settingsArray, string packageName) {
            ModSettingsParseResult parsed = ModSettingsSchemaParser.Parse(settingsArray, packageName);
            foreach (ModSettingsIssue issue in parsed.Issues) {
                Log.Error($"[ModSettings] {issue.Code} at {issue.Path}: {issue.Message}");
            }
            return parsed.Document.Pages.Select(ConvertPage).ToList();
        }

        /// <summary>按值类型选默认编辑器能力。返回 null 表示没有内置编辑器。</summary>
        public static string GetDefaultEditorName(Type valueType) =>
            ModSettingEditorRegistry.GetDefaultCapability(valueType);

        static RuntimeModSettingPage ConvertPage(Survivalcraft.Mods.Contracts.Settings.ModSettingPage source) {
            List<RuntimeModSettingElement> items = [];
            foreach (Survivalcraft.Mods.Contracts.Settings.ModSettingNode node in source.Items) {
                if (node is Survivalcraft.Mods.Contracts.Settings.ModSettingPage childPage) {
                    items.Add(ConvertPage(childPage));
                }
                else if (node is Survivalcraft.Mods.Contracts.Settings.ModSettingItem item) {
                    RuntimeModSettingItem converted = ConvertItem(item);
                    if (converted != null) {
                        items.Add(converted);
                    }
                }
                else if (node is Survivalcraft.Mods.Contracts.Settings.ModSettingLabel label) {
                    items.Add(new RuntimeModSettingLabel { Id = label.Id, Text = label.Text });
                }
                else if (node is Survivalcraft.Mods.Contracts.Settings.ModSettingSeparator) {
                    items.Add(new RuntimeModSettingSeparator());
                }
            }
            return new() {
                Id = source.Id,
                Name = source.Name,
                Title = source.Title,
                Description = source.Description,
                Items = Array.AsReadOnly(items.ToArray())
            };
        }

        static RuntimeModSettingItem ConvertItem(Survivalcraft.Mods.Contracts.Settings.ModSettingItem source) {
            Type type = ResolveType(source.ValueType);
            if (type == null) {
                Log.Error("[ModSettings] " + L("TypeResolveFailed", "Type '{0}' of setting '{1}' could not be resolved, skipped", source.ValueType, source.Id));
                return null;
            }

            object defaultValue = GetDefaultOf(type);
            if (source.DefaultValue is JsonElement defaultElement) {
                try {
                    defaultValue = ConvertValue(type, defaultElement);
                }
                catch (Exception exception) {
                    Log.Error("[ModSettings] " + L("DefaultParseFailed", "Default parse failed, using default({0}): {1}", type.Name, exception.Message));
                }
            }
            return new RuntimeModSettingItem {
                Id = source.Id,
                Name = source.Name,
                Description = source.Description,
                Type = type,
                Default = defaultValue,
                EditorName = ResolveEditor(source.Editor, type),
                EditorProperties = source.EditorProperties
            };
        }

        static Type ResolveType(string typeStr) {
            if (string.IsNullOrEmpty(typeStr)) return null;
            // FindType 依赖全限定名或已注册短名表；简单名未注册时 GetType 查不到（只查全局命名空间）。
            // 内置类型多在 Game 命名空间，简单名补该前缀；模组自定义类型应以全限定名声明。
            Type t = TypeCache.FindType(typeStr, true, false);
            if (t == null && !typeStr.Contains('.')) {
                t = TypeCache.FindType("Game." + typeStr, true, false);
            }
            return t;
        }

        static object GetDefaultOf(Type type) {
            if (type == typeof(bool)) return false;
            if (type.IsValueType) return Activator.CreateInstance(type); // 数值=0，enum=首项
            return null;
        }

        /// <summary>JSON 值 → 字符串表示 → HumanReadableConverter 转值。</summary>
        internal static object ConvertValue(Type type, JsonElement valueEl) {
            string s = ValueElementToString(valueEl);
            return HumanReadableConverter.ConvertFromString(type, s);
        }

        static string ValueElementToString(JsonElement el) {
            return el.ValueKind switch {
                JsonValueKind.String => el.GetString(),
                JsonValueKind.True => "True",
                JsonValueKind.False => "False",
                JsonValueKind.Number => el.GetRawText(),
                _ => el.GetRawText()
            };
        }

        static string ResolveEditor(string editorName, Type valueType) {
            if (!string.IsNullOrWhiteSpace(editorName)) {
                if (ModSettingEditorRegistry.IsRegistered(editorName)) {
                    return editorName;
                }
                Log.Error("[ModSettings] " + L("EditorResolveFailed", "Editor capability '{0}' is not registered, falling back to the default editor", editorName));
            }
            return GetDefaultEditorName(valueType);
        }

        /// <summary>取本类命名空间下本地化日志串，未命中回退 engDefault，string.Format 填参数。</summary>
        static string L(string key, string engDefault, params object[] args) {
            if (!LanguageControl.TryGet(out string s, nameof(ModSettingsParser), key)) s = engDefault;
            return string.Format(s, args);
        }
    }
}
