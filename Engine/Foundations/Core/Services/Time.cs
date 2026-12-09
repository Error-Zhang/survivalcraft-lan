using System.Diagnostics;

namespace Engine {
    public static class Time {
        readonly record struct DelayedExecutionRequest(double Time, int Frame, Action Action, object Owner) {
            public bool IsDue(double time, int frame) =>
                Action != null && ((Time >= 0.0 && time >= Time) || (Frame >= 0 && frame >= Frame));
        }

        static long? m_startTicks;

        static readonly Lock m_delayedExecutionLock = new();
        static readonly List<DelayedExecutionRequest> m_delayedExecutions = [];
        static bool m_executingDelayedActions;

        static int m_fpsStartFrameIndex;

        static double m_fpsStartTime;

        static float m_fpsCpuTime;

        static float m_remainingDuration;
        public static int FrameIndex { get; private set; }

        public static long Ticks {
            get {
                long timestamp = Stopwatch.GetTimestamp();
                m_startTicks ??= timestamp;
                return timestamp - m_startTicks.Value;
            }
        }

        public static long TicksPerSecond => Stopwatch.Frequency;

        public static double RealTime => Ticks / (double)TicksPerSecond;

        public static double PreviousFrameStartTime { get; private set; }

        public static double FrameStartTime { get; private set; }

        public static float PreviousFrameDuration { get; private set; }

        public static float FrameDuration { get; private set; }

        public static float CpuFrameDuration { get; private set; }

        public static float AverageFrameDuration { get; private set; }

        public static float AverageCpuFrameDuration { get; private set; }

        public static float FrameDurationLimit { get; set; }

        public static bool SingleEvent(double time) {
            if (FrameStartTime >= time) {
                return PreviousFrameStartTime < time;
            }
            return false;
        }

        public static bool PeriodicEvent(double period, double offset) {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(period, 0d);
            double num = FrameStartTime - offset;
            double num2 = Math.Floor(num / period) * period;
            return num >= num2 && num - FrameDuration < num2;
        }

        public static void QueueTimeDelayedExecution(double time, Action action, object owner = null) {
            ArgumentNullException.ThrowIfNull(action);
            lock (m_delayedExecutionLock) {
                m_delayedExecutions.Add(new DelayedExecutionRequest(time, -1, action, owner));
            }
        }

        public static void QueueFrameIndexDelayedExecution(int frameIndex, Action action, object owner = null) {
            ArgumentNullException.ThrowIfNull(action);
            lock (m_delayedExecutionLock) {
                m_delayedExecutions.Add(new DelayedExecutionRequest(-1.0, frameIndex, action, owner));
            }
        }

        public static void CancelDelayedExecutions(object owner) {
            ArgumentNullException.ThrowIfNull(owner);
            lock (m_delayedExecutionLock) {
                for (int index = 0; index < m_delayedExecutions.Count; index++) {
                    if (ReferenceEquals(m_delayedExecutions[index].Owner, owner)) {
                        // 立即释放闭包，执行中的帧继续使用原来的队列索引。
                        m_delayedExecutions[index] = default;
                    }
                }
                if (!m_executingDelayedActions) {
                    m_delayedExecutions.RemoveAll(static request => request.Action == null);
                }
            }
        }

        internal static void BeforeFrame() {
            double realTime = RealTime;
            PreviousFrameDuration = FrameDuration;
            FrameDuration = (float)(realTime - FrameStartTime);
            PreviousFrameStartTime = FrameStartTime;
            FrameStartTime = realTime;
            if (FrameStartTime >= m_fpsStartTime + 1.0) {
                int frameCount = FrameIndex - m_fpsStartFrameIndex;
                if (frameCount > 0) {
                    AverageFrameDuration = (float)(FrameStartTime - m_fpsStartTime) / frameCount;
                    AverageCpuFrameDuration = m_fpsCpuTime / frameCount;
                }
                m_fpsStartTime = FrameStartTime;
                m_fpsCpuTime = 0f;
                m_fpsStartFrameIndex = FrameIndex;
            }
            ExecuteDelayedActions(FrameStartTime, FrameIndex);
        }

        static void ExecuteDelayedActions(double time, int frame) {
            int count;
            lock (m_delayedExecutionLock) {
                if (m_executingDelayedActions || m_delayedExecutions.Count == 0) {
                    return;
                }
                m_executingDelayedActions = true;
                // 本帧只处理推进时已在队列中的请求。
                count = m_delayedExecutions.Count;
            }

            try {
                int index = 0;
                while (index < count) {
                    Action nextAction = null;
                    lock (m_delayedExecutionLock) {
                        while (index < count) {
                            DelayedExecutionRequest request = m_delayedExecutions[index];
                            if (request.IsDue(time, frame)) {
                                // 取出即进入执行阶段，回调在锁外运行。
                                nextAction = request.Action;
                                m_delayedExecutions[index++] = default;
                                break;
                            }
                            index++;
                        }
                    }
                    nextAction?.Invoke();
                }
            }
            finally {
                lock (m_delayedExecutionLock) {
                    m_delayedExecutions.RemoveAll(static request => request.Action == null);
                    m_executingDelayedActions = false;
                }
            }
        }

        internal static void AfterFrame(bool applyFrameDurationLimit = true) {
            CpuFrameDuration = (float)(RealTime - FrameStartTime);
            m_fpsCpuTime += CpuFrameDuration;
            FrameIndex++;
            if (applyFrameDurationLimit && FrameDurationLimit > 0f) {
                float num = Math.Clamp(FrameDurationLimit, 0f, 1f);
                m_remainingDuration = Math.Clamp(m_remainingDuration + num - FrameDuration, 0f, 2f * num);
                float num2 = (float)(RealTime - FrameStartTime);
                Sleep(m_remainingDuration - num2);
            }
        }

        static void Sleep(double duration) {
            Task.Delay((int)Math.Clamp(Math.Round(duration * 1000.0), 0.0, 2147483647.0)).Wait();
        }
    }
}
