namespace Engine;

public sealed class FixedStepClock {
    readonly int m_maxStepsPerFrame;
    readonly long m_maxPendingTimeUnits;
    long m_pendingTimeUnits;
    int m_stepsRemainingThisFrame;

    public FixedStepClock(int stepsPerSecond, int maxStepsPerFrame, int maxPendingSteps) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stepsPerSecond);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stepsPerSecond, TimeSpan.TicksPerSecond);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxStepsPerFrame);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxPendingSteps, maxStepsPerFrame);

        StepsPerSecond = stepsPerSecond;
        m_maxStepsPerFrame = maxStepsPerFrame;
        m_maxPendingTimeUnits = (long)maxPendingSteps * TimeSpan.TicksPerSecond;
    }

    public int StepsPerSecond { get; }

    public double StepSeconds => 1d / StepsPerSecond;

    public long StepIndex { get; private set; }

    public double SimulationSeconds => (double)StepIndex / StepsPerSecond;

    public int PendingSteps => (int)(m_pendingTimeUnits / TimeSpan.TicksPerSecond);

    // 消化完本帧步数后，用这个比例在上一步和当前步之间插值。积压时显示当前步。
    public double InterpolationAlpha => Math.Min(1d, (double)m_pendingTimeUnits / TimeSpan.TicksPerSecond);

    // 返回积压已满时拒绝的输入时间。模拟时间只随实际取出的步数推进。
    public TimeSpan BeginFrame(TimeSpan elapsed) {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        long availableTimeUnits = m_maxPendingTimeUnits - m_pendingTimeUnits;
        long acceptedTicks = Math.Min(elapsed.Ticks, availableTimeUnits / StepsPerSecond);
        // 先缩放真实时间再比较步长，避免 30 Hz、60 Hz 的单步取整误差累积。
        m_pendingTimeUnits += acceptedTicks * StepsPerSecond;
        m_stepsRemainingThisFrame = m_maxStepsPerFrame;
        return TimeSpan.FromTicks(elapsed.Ticks - acceptedTicks);
    }

    public void ClearPendingTime() {
        m_pendingTimeUnits = 0;
        m_stepsRemainingThisFrame = 0;
    }

    // 每成功一次，调用方执行一步固定长度的模拟。
    public bool TryAdvanceStep() {
        if (m_stepsRemainingThisFrame == 0 || m_pendingTimeUnits < TimeSpan.TicksPerSecond) {
            return false;
        }
        StepIndex = checked(StepIndex + 1);
        m_pendingTimeUnits -= TimeSpan.TicksPerSecond;
        m_stepsRemainingThisFrame--;
        return true;
    }
}
