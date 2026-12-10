using System.Text.Json;
using System.Collections.ObjectModel;
using NuGet.Versioning;

namespace Game {
    public enum LoadOrder {
        Survivalcraft = -2147483648,
        ThemeMod = -16384,
        Default = 0,
        HelpfulMod = 16384
    }

    public class ModInfo {
        /// <summary>
        /// 模组名称
        /// </summary>
        public string Name;
        /// <summary>
        /// 模组版本，建议符合 Semver 标准： https://semver.org/lang/zh-CN/ <br/>
        /// 另外，相比 Semver 最多 3 个数字（1.2.3），这里支持 4 个数字（1.2.3.4）
        /// </summary>
        public string Version;
        /// <summary>
        /// 模组适配的 API 版本，低于 1.8 的模组将警告不兼容，但还是会尝试加载
        /// </summary>
        public string ApiVersion;
        /// <summary>
        /// 模组描述
        /// </summary>
        public string Description;
        /// <summary>
        /// 模组适配的生存战争游戏版本，没有实际用处
        /// </summary>
        public string ScVersion;
        public string Link;
        public string Author;
        public string PackageName;

        /// <summary>
        /// 模组加载顺序，值越小越先加载，默认为 0<br/>
        /// 建议：主题模组 -100000~-10000，辅助模组 10000~100000<br/>
        /// 注意：玩家能在游戏中手动修改顺序
        /// </summary>
        public int LoadOrder = (int)Game.LoadOrder.Default;

        /// <summary>
        ///     是否作为预加载模组运行。预加载模组会在普通模组程序集进入 CLR 前获得修改程序集镜像的机会。
        /// </summary>
        public bool Preload = false;

        readonly List<string> m_dependencies = [];
        readonly ReadOnlyCollection<string> m_dependenciesView;
        public IReadOnlyList<string> Dependencies => m_dependenciesView;
        public NuGetVersion NuGetVersion;
        public VersionRange ApiVersionRange;
        readonly Dictionary<string, VersionRange> m_dependencyRanges = [];
        readonly ReadOnlyDictionary<string, VersionRange> m_dependencyRangesView;
        public IReadOnlyDictionary<string, VersionRange> DependencyRanges => m_dependencyRangesView;

        /// <summary>
        ///     依赖的富信息（modinfo.json Dependencies 对象写法的值为对象时填充），键 = 包名。<br/>
        ///     仅作展示用途（友好名 / 下载页链接）；键集合恒为 <see cref="DependencyRanges"/> 的子集。
        /// </summary>
        readonly Dictionary<string, ModDependencyDetail> m_dependencyDetails = [];
        readonly ReadOnlyDictionary<string, ModDependencyDetail> m_dependencyDetailsView;
        public IReadOnlyDictionary<string, ModDependencyDetail> DependencyDetails => m_dependencyDetailsView;

        /// <summary>
        ///     非持久性模组<br/>
        ///     该项为 true 时，将不会在存档中记录该模组，从而在移除该模组后，进入存档时，不会警告未安装该模组；适用于不在存档中存储数据、添加方块、添加实体的模组
        /// </summary>
        public bool NonPersistentMod = false;

        /// <summary>
        ///     玩法影响等级，用于标识模组对游戏平衡性的影响程度
        /// </summary>
        public GameplayImpactLevel GameplayImpactLevel = GameplayImpactLevel.Cosmetic;

        /// <summary>
        ///     数据驱动设置页面树，由 ModsManager.ParseAllModSettings 在模组 dll 加载后解析 RawSettings 填充
        /// </summary>
        public IReadOnlyList<RuntimeModSettingPage> Settings { get; private set; }

        /// <summary>
        ///     设置项的原始 JSON（Clone 脱离 JsonDocument 生命周期），延迟到 dll 加载后由 ParseAllModSettings 解析为 Settings。<br/>
        ///     来源优先级：modsettings.json &gt; modinfo.json 的 Settings 字段。<br/>
        ///     延迟原因：ParseSettings 的 ResolveType/ResolveEditor 依赖模组类型，而 DeserializeJson 阶段模组 dll 尚未加载。
        /// </summary>
        public JsonElement RawSettings;

        public ModInfo() {
            m_dependenciesView = m_dependencies.AsReadOnly();
            m_dependencyRangesView = new(m_dependencyRanges);
            m_dependencyDetailsView = new(m_dependencyDetails);
        }

        internal void AddDependency(string dependency) => m_dependencies.Add(dependency);

        internal void SetDependencyRange(string packageName, VersionRange range) => m_dependencyRanges.Add(packageName, range);

        internal void SetDependencyDetail(string packageName, ModDependencyDetail detail) => m_dependencyDetails.Add(packageName, detail);

        internal void SetSettings(IReadOnlyList<RuntimeModSettingPage> settings) => Settings = settings;

        public override int GetHashCode() =>
            // ReSharper disable NonReadonlyMemberInGetHashCode
            HashCode.Combine(Name, PackageName, Version);
        // ReSharper restore NonReadonlyMemberInGetHashCode

        public override bool Equals(object obj) => obj is ModInfo && obj.GetHashCode() == GetHashCode();
    }

    /// <summary>
    ///     依赖声明的富信息：modinfo.json Dependencies 对象写法中值为对象时的展示字段
    /// </summary>
    public class ModDependencyDetail {
        /// <summary>依赖模组的友好名称</summary>
        public string Name;
        /// <summary>依赖模组的下载页/主页链接</summary>
        public string Link;
    }
}
