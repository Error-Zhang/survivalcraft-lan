using Engine;
using System.Collections.ObjectModel;
using System.Xml.Linq;

namespace Game;

/// <summary>
/// 管理数据驱动模组设置的运行时快照和索引。
/// 该类不依赖窗口或控件，负责描述符注册、路径索引和值存取，便于无窗口测试和未来服务端复用。
/// </summary>
internal sealed class ModSettingsRuntimeState
{
    readonly Dictionary<string, IReadOnlyList<RuntimeModSettingPage>> m_pages = new(StringComparer.Ordinal);
    readonly ReadOnlyDictionary<string, IReadOnlyList<RuntimeModSettingPage>> m_pagesView;
    readonly Dictionary<string, RuntimeModSettingItem> m_items = new(StringComparer.Ordinal);
    readonly Dictionary<string, Dictionary<string, RuntimeModSettingItem>> m_itemsByPackage = new(StringComparer.Ordinal);
    readonly ModSettingsValueStore m_values = new();

    public ModSettingsRuntimeState()
    {
        m_pagesView = new(m_pages);
    }

    public IReadOnlyDictionary<string, IReadOnlyList<RuntimeModSettingPage>> Pages => m_pagesView;

    public void Clear()
    {
        m_pages.Clear();
        m_items.Clear();
        m_itemsByPackage.Clear();
        m_values.Clear();
    }

    public bool TryGetValue(string key, out object value) => m_values.TryGetValue(key, out value);

    public void SetValue(string key, object value) => m_values.Set(key, value);

    public RuntimeModSettingItem FindItem(string packageName, string[] subPath)
    {
        string key = packageName + "/" + string.Join("/", subPath);
        m_items.TryGetValue(key, out RuntimeModSettingItem item);
        return item;
    }

    public IReadOnlyList<RuntimeModSettingPage> GetPages(string packageName) =>
        m_pages.TryGetValue(packageName, out IReadOnlyList<RuntimeModSettingPage> pages) ? pages : null;

    public void Register(string packageName, IReadOnlyList<RuntimeModSettingPage> pages, XElement persistedMod)
    {
        RemoveRegisteredPackage(packageName);
        if (pages == null || pages.Count == 0)
        {
            return;
        }

        IReadOnlyList<RuntimeModSettingPage> pageSnapshot = Array.AsReadOnly(pages.ToArray());
        m_pages[packageName] = pageSnapshot;
        Dictionary<string, string> persisted = ModSettingsPersistence.ReadValues(persistedMod);
        foreach (RuntimeModSettingPage page in pageSnapshot)
        {
            RegisterElement(packageName, [], page, persisted);
        }
    }

    void RemoveRegisteredPackage(string packageName) {
        if (m_itemsByPackage.TryGetValue(packageName, out Dictionary<string, RuntimeModSettingItem> packageItems)) {
            foreach (string key in packageItems.Keys) {
                m_items.Remove(key);
            }
            m_itemsByPackage.Remove(packageName);
        }

        m_pages.Remove(packageName);
        m_values.RemoveByPrefix(packageName + "/");
    }

    public void SaveDataDriven(string packageName, XElement modElement)
    {
        if (!m_pages.ContainsKey(packageName)
            || !m_itemsByPackage.TryGetValue(packageName, out Dictionary<string, RuntimeModSettingItem> packageItems))
        {
            return;
        }

        ModSettingsPersistence.WriteValues(
            packageName,
            packageItems,
            key => m_values.TryGetValue(key, out object value) ? value : null,
            modElement);
    }

    void RegisterElement(
        string packageName,
        List<string> idChain,
        RuntimeModSettingElement element,
        Dictionary<string, string> persisted)
    {
        if (element is RuntimeModSettingPage page)
        {
            idChain.Add(page.Id);
            foreach (RuntimeModSettingElement child in page.Items)
            {
                RegisterElement(packageName, idChain, child, persisted);
            }
            idChain.RemoveAt(idChain.Count - 1);
            return;
        }

        if (element is not RuntimeModSettingItem item)
        {
            return;
        }

        idChain.Add(item.Id);
        string cachedPath = packageName + "/" + string.Join("/", idChain);
        item.CachedPath = cachedPath;
        m_items[cachedPath] = item;
        if (!m_itemsByPackage.TryGetValue(packageName, out Dictionary<string, RuntimeModSettingItem> packageItems))
        {
            packageItems = new(StringComparer.Ordinal);
            m_itemsByPackage.Add(packageName, packageItems);
        }
        packageItems[cachedPath] = item;
        m_values.Set(cachedPath, LoadItemValue(item, persisted));
        idChain.RemoveAt(idChain.Count - 1);
    }

    static object LoadItemValue(RuntimeModSettingItem item, Dictionary<string, string> persisted)
    {
        string subPath = item.CachedPath[(item.CachedPath.IndexOf('/') + 1)..];
        if (persisted != null && persisted.TryGetValue(subPath, out string valueString))
        {
            if (ModSettingsPersistence.TryConvert(valueString, item.Type, out object value, out Exception error))
            {
                return value;
            }

            if (!LanguageControl.TryGet(out string message, ModSettingsManager.fName, "11"))
            {
                message = "Persisted value parse failed, path={0}, using default: {1}";
            }
            Log.Error("[ModSettings] " + string.Format(message, item.CachedPath, error.Message));
        }
        return item.Default;
    }
}
