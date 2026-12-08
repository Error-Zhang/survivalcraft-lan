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
        /// <summary>解析顶层 Settings 数组 → ModSettingPage 列表。失败返回空列表。</summary>
        public static List<ModSettingPage> ParseSettings(JsonElement settingsArray, string packageName) {
            ModSettingsParseResult parsed = ModSettingsSchemaParser.Parse(settingsArray, packageName);
            foreach (ModSettingsIssue issue in parsed.Issues) {
                Log.Error($"[ModSettings] {issue.Code} at {issue.Path}: {issue.Message}");
            }
            return parsed.Document.Pages.Select(ConvertPage).ToList();
        }

        /// <summary>按值类型选默认 Widget。返回 null 表示无默认（需模组自定义）。</summary>
        public static Type GetDefaultWidgetType(Type valueType) {
            if (valueType == typeof(bool)) return typeof(BoolButtonSettingWidget);
            if (typeof(Enum).IsAssignableFrom(valueType)) return typeof(EnumSelectionDialogSettingWidget);
            if (IsNumeric(valueType)) return typeof(NumberSliderSettingWidget);
            if (valueType == typeof(string)) return typeof(TextBoxSettingWidget);
            return null;
        }

        static ModSettingPage ConvertPage(Survivalcraft.Mods.Contracts.Settings.ModSettingPage source) {
            ModSettingPage page = new() {
                Id = source.Id,
                Name = source.Name,
                Title = source.Title,
                Description = source.Description
            };
            foreach (Survivalcraft.Mods.Contracts.Settings.ModSettingNode node in source.Items) {
                if (node is Survivalcraft.Mods.Contracts.Settings.ModSettingPage childPage) {
                    page.Items.Add(ConvertPage(childPage));
                }
                else if (node is Survivalcraft.Mods.Contracts.Settings.ModSettingItem item) {
                    page.Items.Add(ConvertItem(item));
                }
                else if (node is Survivalcraft.Mods.Contracts.Settings.ModSettingLabel label) {
                    page.Items.Add(new ModSettingLabel { Id = label.Id, Text = label.Text });
                }
                else if (node is Survivalcraft.Mods.Contracts.Settings.ModSettingSeparator) {
                    page.Items.Add(new ModSettingSeparator());
                }
            }
            return page;
        }

        static ModSettingItem ConvertItem(Survivalcraft.Mods.Contracts.Settings.ModSettingItem source) {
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
            return new ModSettingItem {
                Id = source.Id,
                Name = source.Name,
                Description = source.Description,
                Type = type,
                Default = defaultValue,
                WidgetType = ResolveWidget(source.Editor, type),
                WidgetProperties = source.EditorProperties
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

        /// <summary>内置别名/类名直接映射 typeof；模组自定义全限定名走 FindType。</summary>
        static Type ResolveWidget(string widgetStr, Type valueType) {
            if (!string.IsNullOrEmpty(widgetStr)) {
                switch (widgetStr) {
                    case "BoolButtonSettingWidget": return typeof(BoolButtonSettingWidget);
                    case "EnumSelectionDialogSettingWidget": return typeof(EnumSelectionDialogSettingWidget);
                    case "EnumSliderSettingWidget": return typeof(EnumSliderSettingWidget);
                    case "NumberSliderSettingWidget": return typeof(NumberSliderSettingWidget);
                    case "TextBoxSettingWidget": return typeof(TextBoxSettingWidget);
                }
                // 模组自定义 Widget：按全限定名查
                Type t = TypeCache.FindType(widgetStr, true, false);
                if (t != null && typeof(IModSettingItemWidget).IsAssignableFrom(t)) return t;
                Log.Error("[ModSettings] " + L("WidgetResolveFailed", "Widget '{0}' not found or not an IModSettingItemWidget, falling back to default", widgetStr));
            }
            return GetDefaultWidgetType(valueType); // 缺省/不合法 → 类型默认
        }

        static bool IsNumeric(Type t) {
            return t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte)
                || t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort) || t == typeof(sbyte)
                || t == typeof(float) || t == typeof(double) || t == typeof(decimal);
        }

        /// <summary>取本类命名空间下本地化日志串，未命中回退 engDefault，string.Format 填参数。</summary>
        static string L(string key, string engDefault, params object[] args) {
            if (!LanguageControl.TryGet(out string s, nameof(ModSettingsParser), key)) s = engDefault;
            return string.Format(s, args);
        }
    }
}
