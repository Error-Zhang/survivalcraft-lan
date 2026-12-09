using System.Globalization;
using TemplatesDatabase;

namespace Survivalcraft.Simulation;

/// <summary>
/// 保存多个玩家的统计状态，并集中处理统计存档格式。
/// </summary>
public sealed class PlayerStatsCollection
{
    readonly Dictionary<int, PlayerStats> m_values = [];

    public IReadOnlyDictionary<int, PlayerStats> Values => m_values;

    public PlayerStats GetOrAdd(int playerIndex)
    {
        if (!m_values.TryGetValue(playerIndex, out PlayerStats stats))
        {
            stats = new PlayerStats();
            m_values.Add(playerIndex, stats);
        }

        return stats;
    }

    public void Clear() => m_values.Clear();

    public void Load(ValuesDictionary valuesDictionary)
    {
        ArgumentNullException.ThrowIfNull(valuesDictionary);
        Clear();
        foreach ((string key, object value) in valuesDictionary.GetValue<ValuesDictionary>("Stats"))
        {
            PlayerStats stats = new();
            stats.Load((ValuesDictionary)value);
            m_values.Add(int.Parse(key, CultureInfo.InvariantCulture), stats);
        }
    }

    public void Save(ValuesDictionary valuesDictionary)
    {
        ArgumentNullException.ThrowIfNull(valuesDictionary);
        ValuesDictionary statsValues = new();
        valuesDictionary.SetValue("Stats", statsValues);
        foreach ((int playerIndex, PlayerStats stats) in m_values)
        {
            ValuesDictionary playerValues = new();
            statsValues.SetValue(playerIndex.ToString(CultureInfo.InvariantCulture), playerValues);
            stats.Save(playerValues);
        }
    }
}
