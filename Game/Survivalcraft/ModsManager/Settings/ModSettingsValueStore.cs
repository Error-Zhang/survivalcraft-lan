namespace Game;

/// <summary>
/// 保存数据驱动模组设置的运行时值。
/// 该类型只负责值存取，注册、持久化和 UI 事件由上层服务处理，便于无窗口测试。
/// </summary>
internal sealed class ModSettingsValueStore
{
    readonly Dictionary<string, object> m_values = new(StringComparer.Ordinal);

    public void Clear() => m_values.Clear();

    public void Set(string key, object value) => m_values[key] = value;

    public void RemoveByPrefix(string prefix) {
        string[] keys = m_values.Keys
            .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
            .ToArray();
        foreach (string key in keys) {
            m_values.Remove(key);
        }
    }

    public bool TryGetValue(string key, out object value) => m_values.TryGetValue(key, out value);
}
