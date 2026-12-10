using System.Text;
using System.Xml.Linq;
using Engine;
using TemplatesDatabase;
using XmlUtilities;

namespace Game {
    public static class ModSettingsManager {
        /// <summary>
        ///     储存每一个没有使用到的Mod设置的键值对，键：Mod的包名，值：Mod的设置信息XElement
        /// </summary>
        public static IReadOnlyDictionary<string, XElement> ModSettingsCache => m_modSettingsCache;

        /// <summary>
        ///     储存每个模组的键盘鼠标键位映射设置，键：模组包名，值：模组的键位映射设置
        /// </summary>
        public static IReadOnlyDictionary<string, ValuesDictionary> ModKeyboardMapSettings => m_inputMappings.Keyboard;

        /// <summary>
        ///     储存每个模组的手柄键位映射设置，键：模组包名，值：模组的键位映射设置
        /// </summary>
        public static IReadOnlyDictionary<string, ValuesDictionary> ModGamepadMapSettings => m_inputMappings.Gamepad;

        /// <summary>
        ///     储存每个模组的相机设置，键：模组包名，值：模组的相机设置
        /// </summary>
        public static IReadOnlyDictionary<string, ValuesDictionary> ModCameraManageSettings => m_inputMappings.Camera;

        public static IReadOnlyDictionary<string, IReadOnlyList<RuntimeModSettingPage>> ModSettingPages => m_dataDrivenPages;

        // ===== 数据驱动设置层 =====
        static readonly Dictionary<string, XElement> m_modSettingsCache = new(StringComparer.Ordinal);
        static readonly Dictionary<string, IReadOnlyList<RuntimeModSettingPage>> m_dataDrivenPages = new(StringComparer.Ordinal);
        static Dictionary<string, RuntimeModSettingItem> m_dataDrivenItems = new();   // CachedPath -> item
        static readonly Dictionary<string, Dictionary<string, RuntimeModSettingItem>> m_dataDrivenItemsByPackage = new(StringComparer.Ordinal);
        static readonly ModSettingsValueStore m_dataDrivenValues = new();       // CachedPath -> 强类型运行时值
        static readonly ModInputMappingStore m_inputMappings = new();
        static readonly ModSettingsNotifications m_notifications = new();

        public const string fName = "ModSettingsManager";

        /// <summary>LoadModSettings 是否已在本会话调用过。SaveModSettings 据此跳过启动竞态期（LoadModSettings 之前的 Window.Deactivated 等早触发）的空缓存覆写。</summary>
        static bool s_loaded;

        public static Dictionary<string, object> CombinedKeyboardMappingSettings =>
            m_inputMappings.CombineKeyboard(SettingsManager.KeyboardMappingSettings);

        public static Dictionary<string, object> CombinedGamepadMappingSettings =>
            m_inputMappings.CombineGamepad(SettingsManager.GamepadMappingSettings);

        public static Dictionary<string, int> CombinedCameraManageSettings =>
            m_inputMappings.CombineCamera(SettingsManager.CameraManageSettings);

        public static void LoadModSettings() {
            s_loaded = false;
            m_modSettingsCache.Clear();
            m_inputMappings.Clear();
            m_dataDrivenPages.Clear();
            m_dataDrivenItems.Clear();
            m_dataDrivenItemsByPackage.Clear();
            m_dataDrivenValues.Clear();
            if (Storage.FileExists(ModsManager.ModsSettingsPath)) {
                try {
                    using Stream stream = Storage.OpenFile(ModsManager.ModsSettingsPath, OpenFileMode.Read);
                    XElement element = XElement.Load(stream);
                    foreach (XElement modXElement in element.Elements("Mod")) {
                        string packageName = XmlUtils.GetAttributeValue<string>(modXElement, "PackageName");
                        m_modSettingsCache[packageName] = modXElement;
                    }
                }
                catch (Exception e) {
                    if (!LanguageControl.TryGet(out string message, fName, "1")) {
                        message = "Error serializing mod settings file:";
                    }
                    Log.Warning($"{message} {e.Message}");
                }
            }

            //遍历每个模组，加载设置项，如果设置项已加载，就从ModSettingsCache中删除
            try {
                foreach (ModEntity modEntity in ModsManager.ModList) {
                    string packageName = modEntity.modInfo.PackageName;
                    ValuesDictionary modKeyboardSettings = [];
                    ValuesDictionary modGamepadSettings = [];
                    ValuesDictionary modCameraSettings = [];
                    IEnumerable<KeyValuePair<string, object>> keysToAdd = modEntity.Loaders.SelectMany(item => item.GetKeyboardMappings()); //初始化模组默认键位设置
                    IEnumerable<KeyValuePair<string, object>> gamepadKeysToAdd = modEntity.Loaders.SelectMany(item => item.GetGamepadMappings()); //初始化模组默认键位设置
                    IEnumerable<KeyValuePair<string, int>> camerasToAdd = modEntity.Loaders.SelectMany(item => item.GetCameraList()); //初始化模组默认相机设置
                    foreach (KeyValuePair<string, object> item1 in keysToAdd) {
                        modKeyboardSettings.Add(item1.Key, item1.Value);
                    }
                    foreach (KeyValuePair<string, object> item1 in gamepadKeysToAdd) {
                        modGamepadSettings.Add(item1.Key, item1.Value);
                    }
                    foreach (KeyValuePair<string, int> item2 in camerasToAdd) {
                        modCameraSettings.Add(item2.Key, item2.Value);
                    }
                    if (m_modSettingsCache.TryGetValue(packageName, out XElement setting)) {
                        modEntity.LoadSettings(setting);
                        if (setting != null) { //加载模组保存的键位映射、相机设置
                            XElement keyboardMapping = setting.Element("KeyboardMapping");
                            if (keyboardMapping != null) {
                                modKeyboardSettings.ApplyOverrides(keyboardMapping, true);
                            }
                            XElement gamepadMapping = setting.Element("GamepadMapping");
                            if (gamepadMapping != null) {
                                modGamepadSettings.ApplyOverrides(gamepadMapping);
                            }
                            XElement cameraList = setting.Element("CameraList");
                            if (cameraList != null) {
                                modCameraSettings.ApplyOverrides(cameraList, true);
                            }
                        }
                    }
                    m_inputMappings.Set(packageName, modKeyboardSettings, modGamepadSettings, modCameraSettings);
                }
                if (!LanguageControl.TryGet(out string info, fName, "2")) {
                    info = "Loaded mod settings";
                }
                Log.Information(info);
            }
            catch (Exception e) {
                if (!LanguageControl.TryGet(out string str, fName, "3")) {
                    str = "Error loading mod settings:";
                }
                Log.Warning($"{str} {e}");
            }
            RegisterAllDataDriven(); // 文件已读入 ModSettingsCache，按 ModList 注册（命中用持久化值，否则 Default）
            s_loaded = true;
        }

        public static void SaveModSettings() {
            // 启动竞态保护：LoadModSettings 尚未首次运行时，ModSettingsCache/m_dataDrivenPages 为空，
            // 此时写盘会用空内容覆写文件，永久丢失所有模组设置（Window.Deactivated 等可能在加载早期触发 SaveSettings）。
            if (!s_loaded) return;
            foreach (ModEntity modEntity in ModsManager.ModList) {
                string packageName = modEntity.modInfo.PackageName;
                XElement settingsElement = new("Mod");
                XmlUtils.SetAttributeValue(settingsElement, "PackageName", packageName);
                try {
                    modEntity.SaveSettings(settingsElement);
                }
                catch (Exception e) {
                    if (!LanguageControl.TryGet(out string str, fName, "4")) {
                        str = "Error saving the mod settings of [{0}]:";
                    }
                    Log.Warning($"{string.Format(str, packageName)} {e}");
                }
                //保存模组的键盘鼠标键位映射设置
                XElement keyboardMapping = new("KeyboardMapping");
                if (m_inputMappings.Keyboard.TryGetValue(packageName, out ValuesDictionary modKeyboardSettings)
                    && modKeyboardSettings.Count > 0) {
                    modKeyboardSettings.Save(keyboardMapping);
                    settingsElement.Add(keyboardMapping);
                }
                //保存模组的手柄键位映射设置
                XElement gamepadMapping = new("GamepadMapping");
                if (m_inputMappings.Gamepad.TryGetValue(packageName, out ValuesDictionary modGamepadSettings)
                    && modGamepadSettings.Count > 0) {
                    modGamepadSettings.Save(gamepadMapping);
                    settingsElement.Add(gamepadMapping);
                }
                //保存模组的相机设置
                XElement cameraList = new("CameraList");
                if (m_inputMappings.Camera.TryGetValue(packageName, out ValuesDictionary modCameraSettings)
                    && modCameraSettings.Count > 0) {
                    modCameraSettings.Save(cameraList);
                    settingsElement.Add(cameraList);
                }
                SaveDataDriven(packageName, settingsElement);
                //模组保存了设置
                if (settingsElement.Elements().Any()
                    || settingsElement.Attributes().Count() > 1) {
                    m_modSettingsCache[packageName] = settingsElement;
                }
            }
            XElement xElement = new("ModSettings");
            foreach (KeyValuePair<string, XElement> settingElement in m_modSettingsCache) {
                xElement.Add(settingElement.Value);
            }
            try {
                using (Stream stream = Storage.OpenFile(ModsManager.ModsSettingsPath, OpenFileMode.Create)) {
                    XmlUtils.SaveXmlToStream(xElement, stream, Encoding.UTF8, true);
                }
            }
            catch (Exception e) {
                if (!LanguageControl.TryGet(out string str, fName, "5")) {
                    str = "Error saving mod settings file:";
                }
                Log.Warning($"{str} {e.Message}");
            }
            if (!LanguageControl.TryGet(out string info, fName, "6")) {
                info = "Saved mod settings";
            }
            Log.Information(info);
        }

        // ===== 数据驱动设置：值存取 =====

        /// <summary>模组读取设置值。path = packageName + 逐级页面 Id + itemId（完整 Id 链，不省略）。</summary>
        public static T Get<T>(params string[] path) {
            string key = string.Join("/", path);
            if (!m_dataDrivenValues.TryGetValue(key, out object v))
                throw new KeyNotFoundException($"ModSettingsManager.Get: 设置项不存在 path=[{key}]");
            if (v is not T t)
                throw new InvalidCastException($"ModSettingsManager.Get: 类型不匹配 path=[{key}] 值类型={v?.GetType()} 请求={typeof(T)}");
            return t;
        }

        public static bool TryGet<T>(out T value, params string[] path) {
            string key = string.Join("/", path);
            if (m_dataDrivenValues.TryGetValue(key, out object v)) {
                if (v is T t) {
                    value = t;
                    return true;
                }
            }
            value = default;
            return false;
        }

        /// <summary>热路径：按描述符高速取值（零字符串拼接）。</summary>
        public static T Get<T>(RuntimeModSettingItem item) {
            if (!m_dataDrivenValues.TryGetValue(item.CachedPath, out object v))
                throw new KeyNotFoundException($"ModSettingsManager.Get: 设置项不存在 path=[{item.CachedPath}]");
            if (v is not T t)
                throw new InvalidCastException($"ModSettingsManager.Get: 类型不匹配 path=[{item.CachedPath}] 值类型={v?.GetType()} 请求={typeof(T)}");
            return t;
        }

        public static bool TryGet<T>(out T value, RuntimeModSettingItem item) {
            if (m_dataDrivenValues.TryGetValue(item.CachedPath, out object v)) {
                if (v is T t) {
                    value = t;
                    return true;
                }
            }
            value = default;
            return false;
        }

        /// <summary>UI 取当前值（raw object，无类型校验，含 null）。模组读取请用 Get&lt;T&gt;。</summary>
        internal static object GetValue(string[] path) {
            string key = string.Join("/", path);
            m_dataDrivenValues.TryGetValue(key, out object v);
            return v;
        }

        /// <summary>热路径：按 packageName + subPath（不含 packageName）查描述符。</summary>
        public static RuntimeModSettingItem FindItem(string packageName, params string[] subPath) {
            string key = packageName + "/" + string.Join("/", subPath);
            m_dataDrivenItems.TryGetValue(key, out RuntimeModSettingItem item);
            return item;
        }

        /// <summary>值变更事件：Set 写完字典后触发，参数 (key, value)，key = string.Join("/", path) 与 RuntimeModSettingItem.CachedPath 同形。供 UI 层订阅以刷新显示。订阅者抛异常不影响其它订阅者（逐委托 try/catch）。</summary>
        public static event Action<string, object> SettingChanged {
            add => m_notifications.SettingChanged += value;
            remove => m_notifications.SettingChanged -= value;
        }

        /// <summary>Widget 写回值。更新字典 + 精准分发 OnSettingChanged。</summary>
        public static void Set(string[] path, object value) {
            if (path == null || path.Length == 0) return;
            string key = string.Join("/", path);
            m_dataDrivenValues.Set(key, value);
            m_notifications.Notify(key, value);
        }

        // ===== 数据驱动设置：注册 / 持久化 / 生命周期 =====

        public static IReadOnlyList<RuntimeModSettingPage> GetPages(string packageName) =>
            m_dataDrivenPages.TryGetValue(packageName, out IReadOnlyList<RuntimeModSettingPage> pages) ? pages : null;

        // LoadModSettings 调：清空 + 按 ModList 注册（cache 已填或空）
        static void RegisterAllDataDriven() {
            m_dataDrivenPages.Clear();
            m_dataDrivenItems.Clear();
            m_dataDrivenValues.Clear();
            foreach (ModEntity modEntity in ModsManager.ModList) {
                string packageName = modEntity.modInfo.PackageName;
                m_modSettingsCache.TryGetValue(packageName, out XElement cacheEl);
                RegisterDataDriven(packageName, modEntity.modInfo.Settings, cacheEl);
            }
        }

        // 仅 ModList 内模组注册：禁用模组不注册，XML 节点靠 ModSettingsCache 保留
        internal static void RegisterDataDriven(string packageName, List<RuntimeModSettingPage> pages, XElement persistedMod) {
            if (pages == null || pages.Count == 0) return;
            m_dataDrivenPages[packageName] = pages.AsReadOnly();
            Dictionary<string, string> persisted = ModSettingsPersistence.ReadValues(persistedMod);
            foreach (RuntimeModSettingPage page in pages)
                RegisterElement(packageName, new List<string>(), page, persisted);
        }

        static void RegisterElement(string packageName, List<string> idChain, RuntimeModSettingElement el, Dictionary<string, string> persisted) {
            if (el is RuntimeModSettingPage page) {
                idChain.Add(page.Id);
                foreach (RuntimeModSettingElement child in page.Items)
                    RegisterElement(packageName, idChain, child, persisted);
                idChain.RemoveAt(idChain.Count - 1);
            }
            else if (el is RuntimeModSettingItem item) {
                idChain.Add(item.Id);
                string cachedPath = packageName + "/" + string.Join("/", idChain);
                item.CachedPath = cachedPath;
                m_dataDrivenItems[cachedPath] = item;
                if (!m_dataDrivenItemsByPackage.TryGetValue(packageName, out Dictionary<string, RuntimeModSettingItem> packageItems)) {
                    packageItems = new(StringComparer.Ordinal);
                    m_dataDrivenItemsByPackage.Add(packageName, packageItems);
                }
                packageItems[cachedPath] = item;
                m_dataDrivenValues.Set(cachedPath, LoadItemValue(item, persisted));
                idChain.RemoveAt(idChain.Count - 1);
            }
            // separator/label 无值，跳过
        }

        static object LoadItemValue(RuntimeModSettingItem item, Dictionary<string, string> persisted) {
            string subPath = item.CachedPath.Substring(item.CachedPath.IndexOf('/') + 1); // 去 packageName/
            if (persisted != null && persisted.TryGetValue(subPath, out string valueStr)) {
                if (ModSettingsPersistence.TryConvert(valueStr, item.Type, out object value, out Exception error)) {
                    return value;
                }
                else {
                    if (!LanguageControl.TryGet(out string msg, fName, "11")) msg = "Persisted value parse failed, path={0}, using default: {1}";
                    Log.Error("[ModSettings] " + string.Format(msg, item.CachedPath, error.Message));
                }
            }
            return item.Default; // 缺失/失败 → Default
        }

        // SaveModSettings 调：写 <DataDrivenSettings>
        internal static void SaveDataDriven(string packageName, XElement modElement) {
            if (!m_dataDrivenPages.TryGetValue(packageName, out IReadOnlyList<RuntimeModSettingPage> pages)
                || pages.Count == 0
                || !m_dataDrivenItemsByPackage.TryGetValue(packageName, out Dictionary<string, RuntimeModSettingItem> packageItems)) {
                return;
            }
            ModSettingsPersistence.WriteValues(
                packageName,
                packageItems,
                key => m_dataDrivenValues.TryGetValue(key, out object value) ? value : null,
                modElement
            );
        }

        public static void ResetModsKeyboardMappingSettings() {
            foreach (ModEntity modEntity in ModsManager.ModList) {
                string packageName = modEntity.modInfo.PackageName;
                if (m_inputMappings.Keyboard.TryGetValue(packageName, out ValuesDictionary keyboardSettings)) {
                    keyboardSettings.Clear();
                    IEnumerable<KeyValuePair<string, object>> keysToAdd = modEntity.Loaders.SelectMany(item => item.GetKeyboardMappings());
                    foreach (KeyValuePair<string, object> item1 in keysToAdd) {
                        keyboardSettings.Add(item1.Key, item1.Value);
                    }
                }
            }
            Log.Information(LanguageControl.Get(fName, "7"));
        }

        public static void ResetModsGamepadMappingSettings() {
            foreach (ModEntity modEntity in ModsManager.ModList) {
                string packageName = modEntity.modInfo.PackageName;
                if (m_inputMappings.Gamepad.TryGetValue(packageName, out ValuesDictionary gamepadSettings)) {
                    gamepadSettings.Clear();
                    IEnumerable<KeyValuePair<string, object>> gamepadKeysToAdd = modEntity.Loaders.SelectMany(item => item.GetGamepadMappings());
                    foreach (KeyValuePair<string, object> item1 in gamepadKeysToAdd) {
                        gamepadSettings.Add(item1.Key, item1.Value);
                    }
                }
            }
            Log.Information(LanguageControl.Get(fName, "9"));
        }

        public static void ResetModsCameraManageSettings() {
            foreach (ModEntity modEntity in ModsManager.ModList) {
                string packageName = modEntity.modInfo.PackageName;
                if (m_inputMappings.Camera.TryGetValue(packageName, out ValuesDictionary cameraSettings)) {
                    cameraSettings.Clear();
                    IEnumerable<KeyValuePair<string, int>> camerasToAdd = modEntity.Loaders.SelectMany(item => item.GetCameraList());
                    foreach (KeyValuePair<string, int> item1 in camerasToAdd) {
                        cameraSettings.Add(item1.Key, item1.Value);
                    }
                }
            }
            Log.Information(LanguageControl.Get(fName, "8"));
        }
    }
}
