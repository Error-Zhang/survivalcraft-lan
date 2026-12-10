namespace Game;

/// <summary>
/// 模组目录的只读投影。
/// 列表的写入只能通过 ModsManager 的注册、重建和排序入口完成。
/// </summary>
public sealed class ModCatalogView : IReadOnlyList<ModEntity>
{
    readonly List<ModEntity> m_items;

    internal ModCatalogView(List<ModEntity> items) => m_items = items;

    public ModEntity this[int index] => m_items[index];

    public int Count => m_items.Count;

    public ModEntity Find(Predicate<ModEntity> match) => m_items.Find(match);

    public int FindIndex(Predicate<ModEntity> match) => m_items.FindIndex(match);

    public IEnumerator<ModEntity> GetEnumerator() => m_items.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

internal sealed class ModCatalogState
{
    readonly List<ModEntity> m_all = [];
    readonly List<ModEntity> m_active = [];

    public ModCatalogState()
    {
        All = new(m_all);
        Active = new(m_active);
    }

    public ModCatalogView All { get; }

    public ModCatalogView Active { get; }

    internal List<ModEntity> ActiveItems => m_active;

    public void Clear()
    {
        m_all.Clear();
        m_active.Clear();
    }

    public void ClearAll() => m_all.Clear();

    public void ClearActive() => m_active.Clear();

    public void AddAll(ModEntity entity) => m_all.Add(entity);

    public void AddAllRange(IEnumerable<ModEntity> entities) => m_all.AddRange(entities);

    public void AddActive(ModEntity entity) => m_active.Add(entity);

    public void RemoveAllAt(int index) => m_all.RemoveAt(index);

    public void RemoveAllByReference(ModEntity entity)
    {
        int index = m_all.FindIndex(candidate => ReferenceEquals(candidate, entity));
        if (index >= 0)
        {
            m_all.RemoveAt(index);
        }
    }

    public void SwapAll(int firstIndex, int secondIndex) =>
        (m_all[firstIndex], m_all[secondIndex]) = (m_all[secondIndex], m_all[firstIndex]);

    public void ReplaceAll(IEnumerable<ModEntity> entities)
    {
        m_all.Clear();
        m_all.AddRange(entities);
    }

    public void RemoveActiveWhere(Predicate<ModEntity> predicate) => m_active.RemoveAll(predicate);

    internal void ReplaceActiveForTesting(IEnumerable<ModEntity> entities)
    {
        m_active.Clear();
        m_active.AddRange(entities);
    }
}
