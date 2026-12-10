using System;

namespace Survivalcraft.Authoritative.Contracts;

/// <summary>
/// 按权威模拟时间触发专用服务器存档。
/// 不读取全局墙上时钟，使无头会话和最小测试可以稳定复现存档节奏。
/// </summary>
public sealed class ServerAutosaveScheduler
{
    readonly double m_intervalSeconds;
    double m_elapsedSeconds;

    public ServerAutosaveScheduler(TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(interval), "存档间隔必须大于零。");
        }

        m_intervalSeconds = interval.TotalSeconds;
    }

    /// <summary>
    /// 推进模拟时间并返回是否应执行一次存档。
    /// 一次调用最多触发一次，过量时间会保留到下一次推进，避免追帧时连续写盘。
    /// </summary>
    public bool Advance(double deltaSeconds)
    {
        if (double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds) || deltaSeconds < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds), "时间增量必须是有限的非负数。");
        }

        double remainingSeconds = m_intervalSeconds - m_elapsedSeconds;
        if (deltaSeconds < remainingSeconds)
        {
            m_elapsedSeconds += deltaSeconds;
            return false;
        }

        m_elapsedSeconds = (deltaSeconds - remainingSeconds) % m_intervalSeconds;
        return true;
    }
}
