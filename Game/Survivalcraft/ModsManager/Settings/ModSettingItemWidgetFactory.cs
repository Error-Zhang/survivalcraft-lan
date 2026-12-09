using Engine;

namespace Game {
    /// <summary>
    /// 按 descriptor.EditorName 从编辑器能力注册表创建 IModSettingItemWidget。
    /// 实例化后查 Supports(Type)，不满足回退默认 Widget；默认也不满足返回 null（Screen 跳过该项 + Log）。
    /// 回退时被丢弃的首选 Widget 已在 Initialize 建好控件树，但未挂入 Screen，由 GC 回收，不持有需显式释放的资源。
    /// </summary>
    public static class ModSettingItemWidgetFactory {
        public static IModSettingItemWidget Create(RuntimeModSettingItem descriptor, object currentValue, string nameText, string descriptionText) {
            IModSettingItemWidget widget = TryCreate(descriptor.EditorName, descriptor, currentValue, nameText, descriptionText);
            if (widget != null && widget.Supports(descriptor.Type)) return widget;
            string defaultEditor = ModSettingsParser.GetDefaultEditorName(descriptor.Type);
            if (defaultEditor != null) {
                IModSettingItemWidget fallback = TryCreate(defaultEditor, descriptor, currentValue, nameText, descriptionText);
                if (fallback != null && fallback.Supports(descriptor.Type)) {
                    Log.Error("[ModSettings] " + L("WidgetFallback", "Setting '{0}' editor unsupported, fell back to default '{1}'.", descriptor.Id, defaultEditor));
                    return fallback;
                }
            }
            Log.Error("[ModSettings] " + L("WidgetNone", "Setting '{0}' has no usable widget (type {1}), skipped.", descriptor.Id, descriptor.Type.Name));
            return null;
        }

        static IModSettingItemWidget TryCreate(string capability, RuntimeModSettingItem descriptor, object currentValue, string nameText, string descriptionText) {
            if (string.IsNullOrWhiteSpace(capability)) return null;
            try {
                IModSettingItemWidget widget = ModSettingEditorRegistry.Create(capability);
                widget?.Initialize(descriptor, currentValue, nameText, descriptionText);
                return widget;
            }
            catch (Exception e) { Log.Error("[ModSettings] " + L("WidgetCreateFailed", "Editor '{0}' instantiation failed: {1}", capability, e.Message)); return null; }
        }

        /// <summary>取本类命名空间下本地化日志串，未命中回退 engDefault，string.Format 填参数。</summary>
        static string L(string key, string engDefault, params object[] args) {
            if (!LanguageControl.TryGet(out string s, nameof(ModSettingItemWidgetFactory), key)) s = engDefault;
            return string.Format(s, args);
        }
    }
}
