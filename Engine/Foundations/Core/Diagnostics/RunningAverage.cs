namespace Engine;

public class RunningAverage {
    readonly TimeProvider m_timeProvider;
    readonly TimeSpan m_period;
    long m_windowStart;
    double m_sum;
    long m_count;

    public float Value { get; private set; }

    public RunningAverage(float period, TimeProvider timeProvider = null) {
        if (!float.IsFinite(period) || period <= 0f || period > TimeSpan.MaxValue.TotalSeconds) {
            throw new ArgumentOutOfRangeException(nameof(period));
        }
        m_period = TimeSpan.FromSeconds(period);
        if (m_period == TimeSpan.Zero) {
            throw new ArgumentOutOfRangeException(nameof(period));
        }
        m_timeProvider = timeProvider ?? TimeProvider.System;
    }

    public void AddSample(float sample) {
        if (!float.IsFinite(sample)) {
            return;
        }
        long now = m_timeProvider.GetTimestamp();
        if (m_count == 0) {
            m_windowStart = now;
            Value = sample;
        }
        else if (m_timeProvider.GetElapsedTime(m_windowStart, now) >= m_period) {
            // 窗口边界的样本属于下一组，先公布上一组平均值。
            Value = (float)(m_sum / m_count);
            m_windowStart = now;
            m_sum = 0d;
            m_count = 0;
        }
        m_sum += sample;
        m_count++;
    }
}
