// Game.ModsManager

using System.IO.Compression;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Engine;
using Engine.Graphics;
using Engine.Serialization;
using Engine.Platform;
using Game;
using Game.IContentReader;
using NuGet.Versioning;
using Survivalcraft.Mods.Contracts;
using XmlUtilities;
public static class ModsManager {
    public static string ModSuffix = ".scmod";
    public static string APIVersionString = "1.9.5.1";
    public static string ShortAPIVersionString = "1.9";
    public static NuGetVersion APINuGetVersion = new(1, 9, 5, 1);
    public static string GameVersion = "2.4.0.0";
    public static string ShortGameVersion = "2.4";
    public static string ReportLink = "https://atomgit.com/SC-SPM/SurvivalcraftApi/issues";
    public static string fName = "ModsManager";

    [Obsolete("使用ApiVersionString")]
    public enum ApiVersionEnum //不准确，弃用
    {
        Version15x = 3,
        Version170 = 17,
        Version180 = 18
    }

    [Obsolete("使用ApiVersionString")] public const ApiVersionEnum ApiVersion = ApiVersionEnum.Version180;

    static readonly GameModStorage.Options s_storage = GameModStorage.TakeSnapshot();

    // 等宿主配置完成后，首次使用时才解析应用路径。
    static ModsManager() { }

    public static string ExternalPath => s_storage.ExternalPath;
    public static string DocPath = s_storage.DocPath;
    public static string WorldsDirectoryName = $"{DocPath}/Worlds";
    public static string ProcessModListPath = $"{ExternalPath}/ProcessModLists";
    public static string ModCachePath = $"{ExternalPath}/ModsCache";

    public static string ScreenCapturePath { get; } = $"{ExternalPath}/ScreenCapture";

    public static string UserDataPath { get; } = $"{DocPath}/UserId.dat";
    public static string CharacterSkinsDirectoryName { get; } = $"{DocPath}/CharacterSkins";
    public static string FurniturePacksDirectoryName { get; } = $"{DocPath}/FurniturePacks";

    public static string BlockTexturesDirectoryName { get; } = $"{DocPath}/TexturePacks";
    public static string CommunityContentCachePath { get; } = $"{DocPath}/CommunityContentCache.xml";
    public static string OriginalCommunityContentCachePath { get; } = $"{DocPath}/OriginalCommunityContentCache.xml";
    public static string ModsSettingsPath { get; } = $"{DocPath}/ModSettings.xml";
    public static string SettingPath { get; } = $"{DocPath}/Settings.xml";
    public static string ConfigsPath { get; } = $"{DocPath}/Configs.xml";
    public static string LogPath { get; } = $"{ExternalPath}/Bugs";
    public static string ModsPath = $"{ExternalPath}/Mods";
    public static string FontsPath { get; } = $"{DocPath}/Fonts";
    public static string InternalModsPath => s_storage.BundledModsPath ?? ModsPath;
    public static bool IsAndroid => PlatformInfo.Current == PlatformKind.Android;
    //public static bool IsAndroid => VersionsManager.Platform == Platform.Android;

    internal static SurvivalCraftModEntity SurvivalCraftModEntity;
    internal static ModEntity FastDebugModEntity;
    internal static bool ConfigLoaded;

    public class ModSettings {
        public string languageType = string.Empty;
    }

    public sealed class ModHook {
        readonly List<ModLoader> m_loaders = [];
        readonly ReadOnlyCollection<ModLoader> m_loadersView;

        public ModHook(string name, IEnumerable<ModLoader> loaders = null) {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            HookName = name;
            m_loadersView = m_loaders.AsReadOnly();
            if (loaders != null) {
                m_loaders.AddRange(loaders);
            }
        }

        public string HookName { get; }
        public IReadOnlyList<ModLoader> Loaders => m_loadersView;

        internal void Add(ModLoader modLoader) {
            ArgumentNullException.ThrowIfNull(modLoader);
            m_loaders.Add(modLoader);
        }

        internal void Remove(ModLoader modLoader) {
            m_loaders.Remove(modLoader);
        }
    }

    static bool AllowContinue = true;
    static readonly Dictionary<string, string> s_configs = new(StringComparer.Ordinal);
    public static IReadOnlyDictionary<string, string> Configs => s_configs;
    static readonly ModCatalogState s_catalog = new();
    /// <summary>
    /// 所有模组，含禁用、未生效的，只读目录视图。
    /// </summary>
    public static ModCatalogView ModListAll => s_catalog.All;
    /// <summary>
    /// 所有已启用且生效的模组，只读目录视图。
    /// </summary>
    public static ModCatalogView ModList => s_catalog.Active;

    internal static List<ModEntity> ActiveModList => s_catalog.ActiveItems;
    /// <summary>
    /// 含所有已启用的模组
    /// </summary>
    static readonly Dictionary<string, ModEntity> s_packageNameToModEntity = new(StringComparer.Ordinal);
    static readonly ReadOnlyDictionary<string, ModEntity> s_packageNameToModEntityView =
        new(s_packageNameToModEntity);
    public static IReadOnlyDictionary<string, ModEntity> PackageNameToModEntity => s_packageNameToModEntityView;
    static readonly List<ModLoader> s_modLoaders = [];
    static readonly ReadOnlyCollection<ModLoader> s_modLoadersView = s_modLoaders.AsReadOnly();
    public static IReadOnlyList<ModLoader> ModLoaders => s_modLoadersView;

    //仅手动禁用的
    static readonly Dictionary<string, HashSet<string>> s_disabledMods = new(StringComparer.Ordinal);
    public static IReadOnlyDictionary<string, HashSet<string>> DisabledMods => s_disabledMods;

    public static void ReplaceDisabledMods(IEnumerable<KeyValuePair<string, HashSet<string>>> values) {
        ArgumentNullException.ThrowIfNull(values);
        s_disabledMods.Clear();
        foreach ((string packageName, HashSet<string> versions) in values) {
            s_disabledMods[packageName] = versions;
        }
    }

    public static void SetDisabledVersions(string packageName, HashSet<string> versions) {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);
        ArgumentNullException.ThrowIfNull(versions);
        s_disabledMods[packageName] = versions;
    }

    public static bool RemoveDisabledMod(string packageName) => s_disabledMods.Remove(packageName);

    static readonly Dictionary<string, ModHook> s_modHooks = new(StringComparer.Ordinal);
    static readonly ReadOnlyDictionary<string, ModHook> s_modHooksView = new(s_modHooks);
    public static IReadOnlyDictionary<string, ModHook> ModHooks => s_modHooksView;
    static readonly Dictionary<string, Assembly> s_dlls = new(StringComparer.Ordinal);
    static readonly ReadOnlyDictionary<string, Assembly> s_dllsView = new(s_dlls);
    public static IReadOnlyDictionary<string, Assembly> Dlls => s_dllsView;

    public static bool TryGetHook(string hookName, out ModHook hook) => s_modHooks.TryGetValue(hookName, out hook);

    public static bool TryGetModEntity(string packageName, out ModEntity modEntity) =>
        s_packageNameToModEntity.TryGetValue(packageName, out modEntity);

    internal static bool RegisterModEntity(string packageName, ModEntity modEntity) {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);
        ArgumentNullException.ThrowIfNull(modEntity);
        return s_packageNameToModEntity.TryAdd(packageName, modEntity);
    }

    internal static bool RemoveModEntity(string packageName) => s_packageNameToModEntity.Remove(packageName);

    internal static void RegisterModLoader(ModLoader modLoader) {
        ArgumentNullException.ThrowIfNull(modLoader);
        s_modLoaders.Add(modLoader);
    }

    internal static void ClearModLoaders() => s_modLoaders.Clear();

    internal static void SetHookForTesting(string hookName, ModHook hook) {
        ArgumentException.ThrowIfNullOrWhiteSpace(hookName);
        ArgumentNullException.ThrowIfNull(hook);
        s_modHooks[hookName] = hook;
    }

    internal static bool RemoveHookForTesting(string hookName) => s_modHooks.Remove(hookName);

    internal static void ClearHooks() {
        s_modHooks.Clear();
        s_tempModHooks.Clear();
    }

    public static bool GetModEntity(string packagename, out ModEntity modEntity) {
        modEntity = ModList.Find(px => px.modInfo.PackageName == packagename);
        return modEntity != null;
    }

    internal static void AddModToAll(ModEntity entity) => s_catalog.AddAll(entity);

    internal static void AddModsToAll(IEnumerable<ModEntity> entities) => s_catalog.AddAllRange(entities);

    internal static void AddActiveMod(ModEntity entity) => s_catalog.AddActive(entity);

    internal static void ClearActiveMods() => s_catalog.ClearActive();

    internal static void RemoveActiveMods(Predicate<ModEntity> predicate) => s_catalog.RemoveActiveWhere(predicate);

    internal static void RemoveActiveMod(ModEntity entity) => s_catalog.RemoveActiveWhere(candidate => ReferenceEquals(candidate, entity));

    internal static void RemoveModFromAll(ModEntity entity) => s_catalog.RemoveAllByReference(entity);

    internal static void SwapModOrder(int firstIndex, int secondIndex) => s_catalog.SwapAll(firstIndex, secondIndex);

    internal static void ReplaceAllMods(IEnumerable<ModEntity> entities) => s_catalog.ReplaceAll(entities);

    internal static void ReplaceActiveModsForTesting(IEnumerable<ModEntity> entities) => s_catalog.ReplaceActiveForTesting(entities);

    public static bool GetAllowContinue() => AllowContinue;

    internal static void Reboot() {
        SettingsManager.SaveSettings();
        SettingsManager.LoadSettings();
        foreach (ModEntity mod in ModList) {
            mod.Dispose();
        }
        ScreensManager.SwitchScreen("Loading");
    }

    /// <summary>
    ///     执行Hook
    /// </summary>
    public static void HookAction(string HookName, Action<ModLoader> action) {
        HookAction(HookName, modLoader => {
            action(modLoader);
            return false;
        });
    }
    public static void HookAction(string HookName, Func<ModLoader, bool> action) {
        if (s_modHooks.TryGetValue(HookName, out ModHook modHook)) {
            foreach (ModLoader modLoader in modHook.Loaders) {
                if (TryInvoke(modHook, modLoader, action)) {
                    break;
                }
            }
        }
    }

    /// <summary>
    ///     反向执行Hook
    /// </summary>
    public static void HookActionReverse(string HookName, Func<ModLoader, bool> action) {
        if (s_modHooks.TryGetValue(HookName, out ModHook modHook)) {
            foreach (ModLoader modLoader in Enumerable.Reverse(modHook.Loaders)) {
                if (TryInvoke(modHook, modLoader, action)) {
                    break;
                }
            }
        }
    }

    // 钩子异常去重表只由调度器维护，避免测试或模组绕过钩子入口改写错误状态。
    static readonly Dictionary<KeyValuePair<ModHook, ModLoader>, bool> s_hookBugLogged = [];

    public static bool TryInvoke(ModHook modHook, ModLoader modLoader, Func<ModLoader, bool> action) {
        if (modLoader is Survivalcraft.Multiplayer.NetworkGameplayHooks && !NetworkManager.HasActiveConnection) {
            return false;
        }
        try {
            if (action.Invoke(modLoader)) {
                return true;
            }
            return false;
        }
        catch (Exception ex) {
            KeyValuePair<ModHook, ModLoader> keyValuePair = new(modHook, modLoader);
            if (!s_hookBugLogged.GetValueOrDefault(keyValuePair, false)) {
                Log.Error(ex);
            }
            s_hookBugLogged[keyValuePair] = true;
            return false;
        }
    }

    // 临时优先队列只存在于模组加载阶段，注册完成后统一转入只读钩子目录。
    static readonly Dictionary<string, PriorityQueue<ModLoader, long>> s_tempModHooks = [];
    static ushort m_registerHookTimes = 0;

    /// <summary>
    ///     注册Hook，优先级默认为 0<br/>
    ///     优先级相同时，执行顺序将不确定
    /// </summary>
    public static void RegisterHook(string hookName, ModLoader modLoader) {
        if (!s_tempModHooks.TryGetValue(hookName, out PriorityQueue<ModLoader, long> pq)) {
            pq = new PriorityQueue<ModLoader, long>();
            s_tempModHooks.Add(hookName, pq);
        }
        pq.Enqueue(modLoader, m_registerHookTimes++);
    }

    /// <summary>
    ///     注册Hook<br/>
    ///     优先级相同时，执行顺序将不确定
    /// </summary>
    /// <param name="hookName"></param>
    /// <param name="modLoader"></param>
    /// <param name="priority">优先级，越小越优先</param>
    public static void RegisterHook(string hookName, ModLoader modLoader, int priority) {
        if (!s_tempModHooks.TryGetValue(hookName, out PriorityQueue<ModLoader, long> pq)) {
            pq = new PriorityQueue<ModLoader, long>();
            s_tempModHooks.Add(hookName, pq);
        }
        pq.Enqueue(modLoader, ((long)priority << 16) | m_registerHookTimes++);
    }

    public static void DealWithTempModHooks() {
        foreach ((string hookName, PriorityQueue<ModLoader, long> pq) in s_tempModHooks) {
            ModHook modHook = new(hookName);
            s_modHooks.Add(hookName, modHook);
            while (pq.TryDequeue(out ModLoader modLoader, out _)) {
                modHook.Add(modLoader);
            }
        }
        s_tempModHooks.Clear();
    }

    /// <summary>
    ///     调用所有预加载模组的程序集预处理入口。
    /// </summary>
    public static void InvokePreloadStart() {
        IReadOnlyList<ModEntity> mods = ModList;
        foreach (ModLoader loader in ModList
                     .Where(mod => mod.modInfo?.Preload == true)
                     .SelectMany(mod => mod.Loaders)) {
            loader.OnPreloadStart(mods);
        }
    }

    /// <summary>
    ///     将尚未加载的普通模组程序集镜像交给预加载模组处理。
    /// </summary>
    public static void InvokePreloadAssemblies(IList<ModAssemblyImage> assemblies) {
        foreach (ModLoader loader in ModList
                     .Where(mod => mod.modInfo?.Preload == true)
                     .SelectMany(mod => mod.Loaders)) {
            loader.OnPreloadAssemblies(assemblies);
        }
    }

    public static T GetInPakOrStorageFile<T>(string filePath, string suffix = "txt") where T : class =>
        ContentManager.Get<T>(filePath, suffix);

    public static ModInfo DeserializeJson(string json) {
        ModManifestParseResult parsed = ModManifestParser.Parse(json);
        if (!parsed.IsValid) {
            string details = string.Join("; ", parsed.Issues.Select(issue => $"{issue.Path}: {issue.Message}"));
            throw new InvalidDataException($"modinfo.json 清单校验失败：{details}");
        }

        ModManifest manifest = parsed.Manifest;
        ModInfo modInfo = new() {
            Name = manifest.Name,
            Version = manifest.Version?.Trim(),
            ApiVersion = manifest.ApiVersion?.Trim(),
            Description = manifest.Description,
            ScVersion = manifest.ScVersion,
            Link = manifest.Link,
            Author = manifest.Author,
            PackageName = manifest.PackageName,
            LoadOrder = manifest.LoadOrder,
            Preload = manifest.Preload,
            NonPersistentMod = manifest.NonPersistent,
            RawSettings = manifest.Settings ?? default
        };

        if (modInfo.Version != null) {
            NuGetVersion.TryParse(modInfo.Version, out modInfo.NuGetVersion);
        }

        string apiVersion = modInfo.ApiVersion;
        if (apiVersion == "1.80") {
            apiVersion = "1.8";
        }
        else if (apiVersion == "1.81") {
            apiVersion = "1.8.1";
        }
        TryParseVersionRange(apiVersion, out modInfo.ApiVersionRange);

        foreach (ModDependency dependency in manifest.Dependencies) {
            string packageName = dependency.PackageName.Trim();
            string versionRange = dependency.VersionRange?.Trim();
            bool anyVersion = string.IsNullOrEmpty(versionRange) || versionRange == "*";
            string dependencyText = anyVersion ? packageName : $"{packageName}:{versionRange}";
            modInfo.Dependencies.Add(dependencyText);
            if (anyVersion) {
                modInfo.DependencyRanges.Add(packageName, VersionRange.All);
            }
            else if (TryParseVersionRange(versionRange, out VersionRange parsedRange)) {
                modInfo.DependencyRanges.Add(packageName, parsedRange);
            }
            else {
                throw new InvalidDataException($"依赖 {packageName} 的版本范围无效：{versionRange}");
            }

            if (!string.IsNullOrWhiteSpace(dependency.Name) || !string.IsNullOrWhiteSpace(dependency.Link)) {
                modInfo.DependencyDetails.Add(packageName, new ModDependencyDetail {
                    Name = dependency.Name,
                    Link = dependency.Link
                });
            }
        }

        if (Enum.TryParse(manifest.GameplayImpactLevel, out GameplayImpactLevel impactLevel)) {
            modInfo.GameplayImpactLevel = impactLevel;
        }
        return modInfo;
    }
    /// <summary>
    /// 解析 modsettings.json：仅当根节点为数组时返回 Clone（脱离 JsonDocument 生命周期），否则返回 default。
    /// 设置项较多时可将 Settings 抽到独立的 modsettings.json，避免 modinfo.json 膨胀；其优先级高于 modinfo.json 的 Settings 字段。
    /// </summary>
    public static JsonElement TryDeserializeSettingsArray(string json) {
        JsonElement root = JsonDocument.Parse(json, JsonDocumentReader.DefaultJsonOptions).RootElement;
        return root.ValueKind == JsonValueKind.Array ? root.Clone() : default;
    }

    /// <summary>
    /// dll 加载完成后解析所有启用模组的 Settings（DeserializeJson/InitResources 阶段仅 Clone 原始 JSON 到 RawSettings，因类型解析依赖模组 dll）。
    /// RawSettings 来源优先级：modsettings.json &gt; modinfo.json 的 Settings 字段。
    /// </summary>
    public static void ParseAllModSettings() {
        foreach (ModEntity modEntity in ModList) {
            ModInfo info = modEntity.modInfo;
            if (info.RawSettings.ValueKind != JsonValueKind.Array) continue;
            try {
                info.Settings = ModSettingsParser.ParseSettings(info.RawSettings, info.PackageName);
            }
            catch (Exception e) {
                // 单模组解析失败不影响其他模组：info.Settings 保持 null，RegisterDataDriven 跳过
                if (!LanguageControl.TryGet(out string msg, ModSettingsManager.fName, "12")) msg = "Settings parse failed for mod '{0}', using empty settings: {1}";
                Log.Error("[ModSettings] " + string.Format(msg, info.PackageName, e.Message));
            }
        }
    }

    public static void SaveModSettings(XElement xElement) {
        foreach (ModEntity modEntity in ModList) {
            modEntity.SaveSettings(xElement);
        }
    }

    public static void SaveConfigs() {
        XElement element = new("Configs");
        foreach (KeyValuePair<string, string> c in Configs) {
            element.SetAttributeValue(c.Key, c.Value);
        }
        using (Stream stream = Storage.OpenFile(ConfigsPath, OpenFileMode.Create)) {
            XmlUtils.SaveXmlToStream(element, stream, Encoding.UTF8, true);
        }
    }

    public static void LoadConfigs() {
        //加载Config
        try {
            if (Storage.FileExists(ConfigsPath)) {
                using (Stream stream = Storage.OpenFile(ConfigsPath, OpenFileMode.Read)) {
                    XElement xElement = XmlUtils.LoadXmlFromStream(stream, null, true);
                    LoadConfigsFromXml(xElement);
                }
            }
        }
        catch (Exception e) {
            Log.Error($"Load configs failed. Reason: {e}");
            ConfigLoaded = false;
        }
    }

    public static void LoadConfigsFromXml(XElement xElement) {
        try {
            if (xElement.Name != "Configs") {
                return;
            }
            foreach (XAttribute c in xElement.Attributes()) {
            if (!s_configs.ContainsKey(c.Name.LocalName)) {
                    SetConfig(c.Name.LocalName, c.Value);
                }
            }
            ConfigLoaded = true;
        }
        catch (Exception e) {
            Log.Error($"Load configs failed. Reason: {e}");
            ConfigLoaded = false;
        }
    }

    public static void LoadModSettings(XElement xElement) {
        foreach (ModEntity modEntity in ModList) {
            modEntity.LoadSettings(xElement);
        }
    }

    public static void SetConfig(string key, string value) {
        if (!s_configs.TryAdd(key, value)) {
            s_configs[key] = value;
        }
    }

    internal static bool RemoveConfigForTesting(string key) => s_configs.Remove(key);

    public static string ImportMod(string name, Stream stream) {
        if (!Storage.DirectoryExists(ModsPath)) {
            Storage.CreateDirectory(ModsPath);
        }
        /*if (!Storage.DirectoryExists(ProcessModListPath)) {
            Storage.CreateDirectory(ProcessModListPath);
        }*/
        string realName = name;
        if (!realName.EndsWith(ModSuffix)) {
            realName = realName + ModSuffix;
        }
        string nameWithoutSuffix = Storage.GetFileNameWithoutExtension(realName);
        string path = Storage.CombinePaths(ModsPath, realName);
        if (Storage.FileExists(path)) {
            throw new FileAlreadyExistsException(path);
        }
        using (Stream fileStream = Storage.OpenFile(path, OpenFileMode.Create)) {
            stream.CopyTo(fileStream);
        }
        return realName;
    }

    /// <summary>
    /// 对所有已生效模组进行操作（名称中的 All 是历史残留）
    /// </summary>
    public static void ModListAllDo(Action<ModEntity> entity) {
        for (int i = 0; i < ModList.Count; i++) {
            entity?.Invoke(ModList[i]);
        }
    }

    public static void Initialize() => Initialize(discoverDynamicMods: true);

    internal static void Initialize(bool discoverDynamicMods) {
        if (!Storage.DirectoryExists(ModsPath)) {
            Storage.CreateDirectory(ModsPath);
        }
        s_modHooks.Clear();
        s_hookBugLogged.Clear();
        s_tempModHooks.Clear();
        m_registerHookTimes = 0;
        s_catalog.Clear();
        s_packageNameToModEntity.Clear();
        s_modLoaders.Clear();
        SurvivalCraftModEntity = new SurvivalCraftModEntity();
        s_catalog.AddAll(SurvivalCraftModEntity);
        if (!discoverDynamicMods || !s_storage.DiscoverDynamicMods) {
            return;
        }
        if (s_storage.BundledModsPath is string bundledModsPath) {
            GetScmods(bundledModsPath, true);
        }
        FastDebugModEntity = new FastDebugModEntity();
        s_catalog.AddAll(FastDebugModEntity);
        GetScmods(ModsPath);
        if (!string.IsNullOrEmpty(SettingsManager.ModLoadAfters)) {
            string[] array = SettingsManager.ModLoadAfters.Split(';');
            if (array.Length > 0
                && array.Length % 2 == 0) {
                for (int i = 0; i < array.Length; i += 2) {
                    string packageName1 = array[i];
                    ModEntity modEntity1 = ModListAll.Find(x => {
                            // 排除待重启实体：LoadOrder 排序只对本进程实际加载的模组有意义
                            if (x.modInfo == null || x.IsDisabled || x.IsPendingRestart) {
                                return false;
                            }
                            return x.modInfo.PackageName == packageName1;
                    }
                    );
                    if (modEntity1 == null) {
                        continue;
                    }
                    string packageName2 = array[i + 1];
                    ModEntity modEntity2 = ModListAll.Find(x => {
                        if (x.modInfo == null || x.IsDisabled || x.IsPendingRestart) {
                            return false;
                        }
                        return x.modInfo.PackageName == packageName2;
                    });
                    if (modEntity2 == null) {
                        continue;
                    }
                    modEntity1.LoadAfter = packageName2;
                }
            }
        }
        SortModListAll();
        EnsureAssemblyResolver();
    }

    private static readonly Lock s_assemblyResolverLock = new();
    private static bool s_assemblyResolverInstalled;

    internal static void EnsureAssemblyResolver() {
        lock (s_assemblyResolverLock) {
            if (s_assemblyResolverInstalled) {
                return;
            }
            AppDomain.CurrentDomain.AssemblyResolve += ResolveModAssembly;
            s_assemblyResolverInstalled = true;
        }
    }

    private static Assembly ResolveModAssembly(object sender, ResolveEventArgs args) {
        try {
            return s_dlls.GetValueOrDefault(args.Name)
                ?? TypeCache.LoadedAssemblies.FirstOrDefault(asm => asm.GetName().FullName == args.Name);
        }
        catch (Exception e) {
            Log.Error($"Load assembly [{args.Name}] failed:{e}");
            Log.Debug(e);
            throw;
        }
    }

    internal static void RegisterModAssembly(Assembly assembly) {
        AssemblyName name = assembly.GetName();
        string fullName = name.FullName;
        if (!s_dlls.TryGetValue(fullName, out Assembly existing)
            || existing.GetName().Version is not Version existingVersion
            || name.Version > existingVersion) {
            s_dlls[fullName] = assembly;
        }
    }

    // By Gemini
    public static void SortModListAll() {
        // 1. 基础排序：先单纯按照 LoadOrder 从小到大排
        List<ModEntity> orderedMods = ModListAll.Where(m => m.modInfo != null)
            .OrderBy(m => m is SurvivalCraftModEntity ? 0 : m.IsSystemMod ? 1 : 2)
            .ThenBy(m => m.modInfo.Preload ? 0 : 1)
            .ThenBy(m => m.modInfo.LoadOrder)
            .ToList();
        // 2. 准备图结构：入度表 (InDegree) 和 邻接表 (AdjList)
        //    键必须用 ModEntity 引用而非 PackageName，否则包名重复的模组会共享同一个键，导致拓扑排序错乱。
        //    ModEntity 重写了 Equals/GetHashCode（基于包名+版本），因此必须使用 ReferenceEqualityComparer 强制按引用比较。
        Dictionary<ModEntity, int> inDegree = new(ReferenceEqualityComparer.Instance);
        Dictionary<ModEntity, List<ModEntity>> adjList = new(ReferenceEqualityComparer.Instance);
        foreach (ModEntity mod in orderedMods) {
            inDegree[mod] = 0;
            adjList[mod] = [];
        }
        // 3. 构建依赖图
        foreach (ModEntity mod in orderedMods) {
            // 使用 HashSet 去重：防止 LoadAfter 和 Dependencies 里出现重复的包名
            HashSet<string> prerequisites = new HashSet<string>();
            if (mod.modInfo.DependencyRanges != null) {
                foreach (string dep in mod.modInfo.DependencyRanges.Keys) {
                    prerequisites.Add(dep);
                }
            }
            if (!string.IsNullOrEmpty(mod.LoadAfter)) {
                prerequisites.Add(mod.LoadAfter);
            }
            foreach (string pre in prerequisites) {
                // 核心需求：无视未找到的依赖项
                // 只有当这个前置模组确实存在于当前列表中时，才建立连接
                foreach (ModEntity preMod in orderedMods) {
                    if (ReferenceEquals(preMod, mod)) {
                        continue;
                    }
                    if (preMod.modInfo.PackageName == pre) {
                        adjList[preMod].Add(mod); // preMod 必须在 mod 之前加载
                        inDegree[mod]++;          // mod 的前置条件 +1
                    }
                }
            }
        }
        // 4. 稳定拓扑排序 (Kahn算法变形)
        List<ModEntity> sortedResult = [];
        List<ModEntity> remainingMods = new(orderedMods);
        while (remainingMods.Count > 0) {
            // 寻找第一个入度为 0（即所有前置模组都已加载）的模组
            // 使用 FindIndex 保证了当多个模组入度为 0 时，优先保持最初的 LoadOrder 顺序
            int index = remainingMods.FindIndex(m => inDegree[m] == 0);
            if (index != -1) {
                ModEntity currentMod = remainingMods[index];
                remainingMods.RemoveAt(index);
                sortedResult.Add(currentMod);
                // currentMod 已经“加载”，解除它对后续模组的阻塞
                foreach (ModEntity dependent in adjList[currentMod]) {
                    inDegree[dependent]--;
                }
            }
            else {
                // 触发此分支说明发生了“循环依赖”
                // 例如：用户手动设置 A 加载在 B 之后，但 B 的 Dependencies 里有 A
                // 为防止卡死或丢失模组，强行把剩下的模组按原 LoadOrder 追加到列表末尾
                sortedResult.AddRange(remainingMods);
                break;
            }
        }
        // 5. 应用排序结果
        s_catalog.ReplaceAll(sortedResult);
    }

    public static void DisposeNotEnabledModsResources() {
        // 用引用比较：判断“该实例是否启用”与去重都应按引用，而非 ModEntity 重写的值相等
        HashSet<ModEntity> notEnabled = new(ReferenceEqualityComparer.Instance);
        foreach (ModEntity entity in ModListAll) {
            if (entity.IsDisabled || !ModList.Contains(entity, ReferenceEqualityComparer.Instance)) {
                notEnabled.Add(entity);
            }
        }
        foreach (ModEntity entity in notEnabled) {
            entity.ModArchive?.Dispose();
            entity.ModArchive = null;
            entity.ModFiles.Clear();
        }
    }

    private static readonly Lock s_rescanLock = new();
    private static Task s_rescanTask;

    /// <summary>
    ///     rescan 合入完成后主线程触发；UI 订阅刷新。拉取式消费者不需要订阅（读 ModListAll 即最新）。
    /// </summary>
    public static event Action ModListRescanned;

    /// <summary>
    ///     路径归一化：统一分隔符与首尾空白，作为 ModListAll 实体与磁盘枚举两侧行对账的对齐键。
    /// </summary>
    public static string NormalizeStoragePath(string path) {
        return string.IsNullOrWhiteSpace(path) ? string.Empty : path.Replace('\\', '/').Trim();
    }

    /// <summary>
    ///     全量对账 Mods 目录与 ModListAll：新文件构造为待重启实体；实体文件消失标
    ///     IsFileDeleted；路径相同但 Size/LastWriteTime 变化（覆盖升级）追加待重启实体。
    ///     后台线程做 IO 与解析（不碰 GL，icon 只解数据），已加载快照读封送主线程，
    ///     合入（Add/排序/释放未启用流/事件）全部主线程。进行中重复调用复用现有任务。
    /// </summary>
    public static Task RescanModsAsync() {
        if (!s_storage.DiscoverDynamicMods) {
            return Task.CompletedTask;
        }

        lock (s_rescanLock) {
            if (s_rescanTask is { IsCompleted: false }) {
                return s_rescanTask;
            }
            s_rescanTask = Task.Run(delegate {
                try {
                    RunRescan();
                }
                catch (Exception e) {
                    Log.Error($"Rescan mods failed: {e}");
                }
            });
            return s_rescanTask;
        }
    }

    private static void RunRescan() {
        if (!Storage.DirectoryExists(ModsPath)) {
            return;
        }

        // 磁盘侧：normalized 路径为键；diskPaths 存原路径（构造实体用），diskMeta 存元数据（对账用）
        Dictionary<string, string> diskPaths = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, (long Size, DateTime LastWrite)> diskMeta = new(StringComparer.OrdinalIgnoreCase);
        foreach (string path in EnumerateScmodFilesRecursive(ModsPath)) {
            string normalized = NormalizeStoragePath(path);
            if (normalized.Length == 0 || diskPaths.ContainsKey(normalized)) {
                continue;
            }
            try {
                diskPaths[normalized] = path;
                diskMeta[normalized] = (Storage.GetFileSize(path), Storage.GetFileLastWriteTime(path));
            }
            catch {
                // 读取元数据失败的文件本轮跳过，下轮对账再试
                diskPaths.Remove(normalized);
                diskMeta.Remove(normalized);
            }
        }

        // 已加载快照：封送主线程读（ModListAll 排序时 Clear+AddRange 不可并发枚举）
        List<ModEntity> snapshot = null;
        Dispatcher.Dispatch(() => snapshot = ModListAll.ToList(), waitUntilCompleted: true);

        List<ModEntity> fileDeleted = [];
        List<ModEntity> stalePending = [];
        HashSet<string> knownPaths = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> pendingPaths = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> replacedPaths = new(StringComparer.OrdinalIgnoreCase);
        foreach (ModEntity entity in snapshot) {
            if (entity?.ModFilePath == null) {
                continue; // 内置实体（SurvivalCraft/FastDebug）无磁盘路径
            }
            string normalized = NormalizeStoragePath(entity.ModFilePath);
            if (normalized.Length == 0) {
                continue;
            }
            if (entity.IsPendingRestart) {
                if (!diskPaths.ContainsKey(normalized)) {
                    // 待重启实体的磁盘文件被手动删除：直接从列表移除（无运行中内容，不标 IsFileDeleted）
                    stalePending.Add(entity);
                }
                else {
                    // 该路径已有待重启实体占位：构造循环不得重造，否则每轮 rescan 重复
                    // 累积副本，且新副本查重时会与旧副本互标 Duplicated
                    pendingPaths.Add(normalized);
                }
                continue;
            }
            knownPaths.Add(normalized);
            if (entity.IsFileDeleted) {
                continue; // 已是尸体：幂等，等待重启收敛
            }
            if (!diskMeta.TryGetValue(normalized, out (long Size, DateTime LastWrite) meta)) {
                fileDeleted.Add(entity);
            }
            else if (meta.Size != entity.Size || meta.LastWrite != entity.LastWriteTimeUtc) {
                // 覆盖升级：旧实体保持已加载，路径追加待重启实体。
                // 旧实体元数据不回写，此判定每轮都命中，靠 pendingPaths 占位防重复追加。
                replacedPaths.Add(normalized);
            }
        }

        // 后台构造新实体：全新路径 + 被覆盖路径
        List<ModEntity> newEntities = [];
        foreach (KeyValuePair<string, string> entry in diskPaths) {
            if (pendingPaths.Contains(entry.Key)) {
                continue; // 该路径已有待重启实体，矩阵"一致→无操作"
            }
            if (knownPaths.Contains(entry.Key) && !replacedPaths.Contains(entry.Key)) {
                continue;
            }
            if (TryCreateModEntity(entry.Value, isSystemMod: false, constructAsPending: true, out ModEntity modEntity)) {
                newEntities.Add(modEntity);
            }
        }

        // 合入主线程：Add/排序/释放未启用流/事件全部主线程
        Dispatcher.Dispatch(delegate {
            foreach (ModEntity entity in stalePending) {
                // ModEntity 重写了 Equals（包名+版本），必须按引用移除，避免误删同包名同版本的其他实体
                for (int i = ModListAll.Count - 1; i >= 0; i--) {
                    if (ReferenceEquals(ModListAll[i], entity)) {
                        s_catalog.RemoveAllAt(i);
                    }
                }
            }
            foreach (ModEntity entity in fileDeleted) {
                entity.IsFileDeleted = true;
            }
            s_catalog.AddAllRange(newEntities);
            SortModListAll();
            // rescan 构造的待重启实体不进 ModList，此处即时释放其包流（与启动尾段同一释放路径）
            DisposeNotEnabledModsResources();
            ModListRescanned?.Invoke();
        }, waitUntilCompleted: true);
    }

    // 递归枚举 Mods 目录下全部 .scmod（对齐 GetScmods 的递归语义），供 rescan 磁盘侧对账
    private static IEnumerable<string> EnumerateScmodFilesRecursive(string path) {
        foreach (string item in Storage.ListFileNames(path)) {
            if (Storage.GetExtension(item).ToLowerInvariant() == ModSuffix) {
                yield return Storage.CombinePaths(path, item);
            }
        }
        foreach (string dir in Storage.ListDirectoryNames(path)) {
            foreach (string child in EnumerateScmodFilesRecursive(Storage.CombinePaths(path, dir))) {
                yield return child;
            }
        }
    }

    public static void AddException(Exception e, bool AllowContinue_ = false) {
        LoadingScreen.Error(e.ToString());
        AllowContinue = !SettingsManager.DisplayLog || AllowContinue_;
    }

    /// <summary>
    ///     获取所有文件
    /// </summary>
    /// <param name="path">文件路径</param>
    /// <param name="isSystemMod">是否将扫描到的模组标记为系统模组</param>
    public static void GetScmods(string path, bool isSystemMod = false) {
        if (!s_storage.DiscoverDynamicMods) {
            return;
        }
        foreach (string item in Storage.ListFileNames(path)) {
            if (Storage.GetExtension(item).ToLowerInvariant() == ModSuffix) {
                string filePath = Storage.CombinePaths(path, item);
                if (TryCreateModEntity(filePath, isSystemMod, constructAsPending: false, out ModEntity modEntity)) {
                    // InitResources 只在后台解出 icon 数据（两段加载），此处主线程补 GPU 上传（Texture2D.Load 直走 GL）
                    modEntity.EnsureIconTexture();
                    s_catalog.AddAll(modEntity);
                }
            }
        }
        foreach (string dir in Storage.ListDirectoryNames(path)) {
            GetScmods(Storage.CombinePaths(path, dir), isSystemMod);
        }
    }

    // 启动（GetScmods）与 rescan（RescanModsAsync）共用的实体构造路径：解密流、modinfo 校验、警告分支保持一致。
    // GetDecipherStream 返回独立内存流并自行关闭传入流，磁盘文件流 using 关闭不影响 ModArchive 存活。
    private static bool TryCreateModEntity(string filePath, bool isSystemMod, bool constructAsPending, out ModEntity modEntity) {
        modEntity = null;
        Stream decoded = null;
        ZipArchive archive = null;
        try {
            using Stream stream = Storage.OpenFile(filePath, OpenFileMode.Read);
            decoded = GetDecipherStream(stream);
            archive = new ZipArchive(decoded, ZipArchiveMode.Read, leaveOpen: false);
            modEntity = new ModEntity(filePath, archive, isSystemMod, constructAsPending);
            if (IsIntegratedMultiplayerPackage(modEntity.modInfo?.PackageName)) {
                modEntity.Dispose();
                modEntity = null;
                return false;
            }
            // rescan 构造即待重启：磁盘有文件而本进程未加载，重启后生效（启动期构造恒为 false）。
            // 已被判定禁用的实体（破损包 modInfo==null/包名非法/重复等）不置待重启——
            // 否则管理屏"待重启"分支先于禁用分支，永不生效的坏包会显示成绿色待重启误导用户。
            modEntity.IsPendingRestart = constructAsPending && !modEntity.IsDisabled;
            if (modEntity.modInfo == null) {
                LoadingScreen.Warning(
                    $"The modinfo.json is missing or broken from [{Storage.GetFileName(modEntity.ModFilePath)}], and this mod will be disabled."
                );
            }
            else if (modEntity.IsDisabled) {
                if (modEntity.DisableReason == ModDisableReason.InvalidPackageName) {
                    LoadingScreen.Warning(
                        $"The package name [{modEntity.modInfo.PackageName}] of [{Storage.GetFileName(modEntity.ModFilePath)}] is not allowed, and this mod will not be loaded."
                    );
                    modEntity = null;
                    return false;
                }
                if (modEntity.DisableReason == ModDisableReason.Duplicated) {
                    // 包名重复通常由用户误操作导致，需要强引导；但仍加入 ModListAll 以便在管理界面查看/删除
                    AddException(new Exception($"Multiple mods with PackageName [{modEntity.modInfo.PackageName}], please keep only one."));
                }
            }
            return true;
        }
        catch (Exception e) {
            AddException(new Exception($"Failed to load mod [{Storage.GetFileName(filePath)}]: {e}"));
            modEntity = null;
            return false;
        }
        finally {
            if (modEntity == null) {
                if (archive != null) {
                    archive.Dispose();
                }
                else {
                    decoded?.Dispose();
                }
            }
        }
    }

    internal static bool IsIntegratedMultiplayerPackage(string packageName) =>
        string.Equals(packageName, "network", StringComparison.OrdinalIgnoreCase)
        || string.Equals(packageName, "compatnet", StringComparison.OrdinalIgnoreCase);

    public static string StreamToString(Stream stream) {
        stream.Seek(0, SeekOrigin.Begin);
        return new StreamReader(stream).ReadToEnd();
    }

    /// <summary>
    ///     将 Stream 转成 byte[]
    /// </summary>
    public static byte[] StreamToBytes(Stream stream) {
        byte[] bytes = new byte[stream.Length];
        stream.Seek(0, SeekOrigin.Begin);
        stream.ReadExactly(bytes);
        // 设置当前流的位置为流的开始
        return bytes;
    }

    [Obsolete("Use GetSha256 instead.")]
    public static string GetMd5(string input) {
        if (PlatformInfo.Current == PlatformKind.Browser) {
            throw new NotSupportedException("MD5 is not supported on browser. Use GetSha256 instead.");
        }
        byte[] data = MD5.HashData(Encoding.Default.GetBytes(input));
        StringBuilder sBuilder = new();
        for (int i = 0; i < data.Length; i++) {
            sBuilder.Append(data[i].ToString("x2"));
        }
        return sBuilder.ToString();
    }

    public static string GetSha256(string input) {
        byte[] data = SHA256.HashData(Encoding.Default.GetBytes(input));
        StringBuilder sBuilder = new();
        for (int i = 0; i < data.Length; i++) {
            sBuilder.Append(data[i].ToString("x2"));
        }
        return sBuilder.ToString();
    }

    public static bool TryParseVersionRange(string value, out VersionRange versionRange) {
        if (string.IsNullOrEmpty(value)) {
            versionRange = null;
            return false;
        }
        value = value.Trim();
        if (value.Length == 0) {
            versionRange = null;
            return false;
        }
        char firstChar = value[0];
        switch (firstChar) {
            case '=': {
                    if (NuGetVersion.TryParse(value.Substring(1), out NuGetVersion nuGetVersion)) {
                        versionRange = new VersionRange(nuGetVersion, true, nuGetVersion, true);
                        return true;
                    }
                    break;
                }
            case '>': {
                    if (value.Length > 1) {
                        if (value[1] == '=') {
                            if (NuGetVersion.TryParse(value.Substring(2), out NuGetVersion nuGetVersion)) {
                                versionRange = new VersionRange(nuGetVersion, true);
                                return true;
                            }
                        }
                        else {
                            if (NuGetVersion.TryParse(value.Substring(1), out NuGetVersion nuGetVersion)) {
                                versionRange = new VersionRange(nuGetVersion, false);
                                return true;
                            }
                        }
                    }
                    break;
                }
            case '<': {
                    if (value.Length > 1) {
                        if (value[1] == '=') {
                            if (NuGetVersion.TryParse(value.Substring(2), out NuGetVersion nuGetVersion)) {
                                versionRange = new VersionRange(null, false, nuGetVersion, true);
                                return true;
                            }
                        }
                        else {
                            if (NuGetVersion.TryParse(value.Substring(1), out NuGetVersion nuGetVersion)) {
                                versionRange = new VersionRange(null, false, nuGetVersion);
                                return true;
                            }
                        }
                    }
                    break;
                }
            case '^': {
                    if (NuGetVersion.TryParse(value.Substring(1), out NuGetVersion nuGetVersion)) {
                        versionRange = new VersionRange(nuGetVersion, true, new NuGetVersion(nuGetVersion.Major + 1, 0, 0, 0));
                        return true;
                    }
                    break;
                }
            case '~': {
                    if (NuGetVersion.TryParse(value.Substring(1), out NuGetVersion nuGetVersion)) {
                        versionRange = new VersionRange(nuGetVersion, true, new NuGetVersion(nuGetVersion.Major, nuGetVersion.Minor + 1, 0, 0));
                        return true;
                    }
                    break;
                }
            default:
                if (VersionRange.TryParse(value, out versionRange)) {
                    return true;
                }
                break;
        }
        versionRange = null;
        return false;
    }

    public static string HeadingCode = "有头有脸天才少年,耍猴表演敢为人先";
    public static string HeadingCode2 = "修改他人mod请获得原作者授权，否则小心出名！";

    public static Stream GetDecipherStream(Stream stream) {
        using MemoryStream sourceStream = new();
        if (stream.CanSeek) {
            stream.Position = 0L;
        }
        stream.CopyTo(sourceStream);
        stream.Dispose();

        byte[] buff = sourceStream.ToArray();
        MemoryStream keepOpenStream = new();
        byte[] hc = Encoding.UTF8.GetBytes(HeadingCode);
        bool decipher = buff.Length >= hc.Length;
        for (int i = 0; decipher && i < hc.Length; i++) {
            if (hc[i] != buff[i]) {
                decipher = false;
            }
        }
        byte[] hc2 = Encoding.UTF8.GetBytes(HeadingCode2);
        bool decipher2 = buff.Length >= hc2.Length;
        for (int i = 0; decipher2 && i < hc2.Length; i++) {
            if (hc2[i] != buff[i]) {
                decipher2 = false;
            }
        }
        if (decipher) {
            byte[] buff2 = new byte[buff.Length - hc.Length];
            for (int i = 0; i < buff2.Length; i++) {
                buff2[i] = buff[buff.Length - 1 - i];
            }
            keepOpenStream.Write(buff2, 0, buff2.Length);
            keepOpenStream.Flush();
        }
        else if (decipher2) {
            byte[] buff2 = new byte[buff.Length - hc2.Length];
            int k = 0;
            int t = 0;
            int l = (buff2.Length + 1) / 2;
            for (int i = 0; i < buff2.Length; i++) {
                if (i % 2 == 0) {
                    buff2[i] = buff[hc2.Length + k];
                    k++;
                }
                else {
                    buff2[i] = buff[hc2.Length + l + t];
                    t++;
                }
            }
            keepOpenStream.Write(buff2, 0, buff2.Length);
            keepOpenStream.Flush();
        }
        else {
            keepOpenStream.Write(buff, 0, buff.Length);
            keepOpenStream.Flush();
        }
        keepOpenStream.Position = 0L;
        return keepOpenStream;
    }

    public static bool StrengtheningMod(string path) {
        Stream stream = Storage.OpenFile(path, OpenFileMode.Read);
        byte[] buff = new byte[stream.Length];
        stream.ReadExactly(buff);
        byte[] hc = Encoding.UTF8.GetBytes(HeadingCode);
        bool decipher = true;
        for (int i = 0; i < hc.Length; i++) {
            if (hc[i] != buff[i]) {
                decipher = false;
                break;
            }
        }
        byte[] hc2 = Encoding.UTF8.GetBytes(HeadingCode2);
        bool decipher2 = true;
        for (int i = 0; i < hc2.Length; i++) {
            if (hc2[i] != buff[i]) {
                decipher2 = false;
                break;
            }
        }
        if (decipher || decipher2) {
            return false;
        }
        byte[] buff2 = new byte[buff.Length + hc2.Length];
        int k = 0;
        int l = hc2.Length;
        for (int i = 0; i < hc2.Length; i++) {
            buff2[i] = hc2[i];
        }
        for (int i = 0; i < buff.Length; i++) {
            if (i % 2 == 0) {
                buff2[k + l] = buff[i];
                k++;
            }
        }
        k = 0;
        l = hc2.Length + (buff.Length + 1) / 2;
        for (int i = 0; i < buff.Length; i++) {
            if (i % 2 != 0) {
                buff2[k + l] = buff[i];
                k++;
            }
        }
        string newPath = $"{path.Substring(0, path.LastIndexOf('.'))}({LanguageControl.Get("ModsManageContentScreen", 63)}).scmod";
        FileStream fileStream = new(Storage.GetSystemPath(newPath), FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
        fileStream.Write(buff2, 0, buff2.Length);
        fileStream.Flush();
        stream.Dispose();
        fileStream.Dispose();
        return true;
    }
#if DEBUG
    public static Stream BytesToStream(byte[] bytes) => new MemoryStream(bytes);

    public static void StreamToFile(Stream stream, string fileName) {
        byte[] bytes = new byte[stream.Length];
        stream.Seek(0, SeekOrigin.Begin);
        stream.ReadExactly(bytes);
        FileStream fs = new(fileName, FileMode.Create);
        BinaryWriter bw = new(fs);
        bw.Write(bytes);
        bw.Close();
        fs.Close();
    }

    public static Stream FileToStream(string fileName) {
        FileStream fileStream = new(fileName, FileMode.Open, FileAccess.Read, FileShare.Read);
        byte[] bytes = new byte[fileStream.Length];
        fileStream.ReadExactly(bytes);
        fileStream.Close();
        Stream stream = new MemoryStream(bytes);
        return stream;
    }

    public static void StreamCompress(Stream input, MemoryStream data) {
        byte[] dat = data.ToArray();
        using GZipStream stream = new(input, CompressionMode.Compress);
        stream.Write(dat, 0, dat.Length);
    }

    public static Stream StreamDecompress(Stream input) {
        MemoryStream outStream = new();
        using GZipStream zipStream = new(input, CompressionMode.Decompress);
        zipStream.CopyTo(outStream);
        zipStream.Close();
        outStream.Seek(0, SeekOrigin.Begin);
        return outStream;
    }

    public enum SourceType {
        positions,
        normals,
        map,
        vertices,
        TEXCOORD,
        VERTEX,
        NORMAL
    }

    public static string ObjectsToStr<T>(T[] arr) {
        if (arr == null) {
            return string.Empty;
        }
        StringBuilder stringBuilder = new();
        for (int i = 0; i < arr.Length; i++) {
            stringBuilder.Append(arr[i] + " ");
        }
        string res = stringBuilder.ToString();
        return res.Substring(0, res.Length - 1);
    }

    public static Vector3 Cal_Normal_3D(Vector3 v1, Vector3 v2, Vector3 v3) {
        float na = (v2.Y - v1.Y) * (v3.Z - v1.Z) - (v2.Z - v1.Z) * (v3.Y - v1.Y);
        float nb = (v2.Z - v1.Z) * (v3.X - v1.X) - (v2.X - v1.Z) * (v3.Z - v1.Z);
        float nc = (v2.X - v1.X) * (v3.Y - v1.Y) - (v2.Y - v1.Y) * (v3.X - v1.X);
        return new Vector3(na, nb, nc);
    }

    public static string GetNetmodDecipheredMd5(string netmodPath) {
        using FileStream fs = new(netmodPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using BufferedStream bs = new(fs);
        using SHA256Managed sha256 = new();
        byte[] hash = sha256.ComputeHash(bs);
        StringBuilder result = new();
        for (int i = 0; i < hash.Length; i++) {
            result.Append(hash[i].ToString("x2"));
        }
        return result.ToString();
    }
#endif

    public static void ShowDisabledModsDialog() {
        StringBuilder sb = new();
        foreach (ModEntity entity in ModListAll) {
            if (entity.IsDisabled
                && entity.DisableReason >= ModDisableReason.NoModInfo) {
                sb.AppendLine(Storage.GetFileName(entity.ModFilePath));
            }
        }
        if (sb.Length > 0) {
            sb.Insert(0, $"{LanguageControl.Get(fName, "7")}\n");
            DialogsManager.ShowDialog(
                null,
                new MessageDialog(
                    LanguageControl.Warning,
                    sb.ToString(),
                    LanguageControl.Yes,
                    LanguageControl.No,
                    button => {
                        if (button == MessageDialogButton.Button1) {
                            ScreensManager.SwitchScreen("ModsManageContent");
                        }
                    }
                )
            );
        }
    }
}
