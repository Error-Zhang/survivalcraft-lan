using Engine;
using GameEntitySystem;
using Survivalcraft.Simulation.Configuration;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Time")]
    public class SubsystemTime : Subsystem {
        public struct DelayedExecutionRequest : IEquatable<DelayedExecutionRequest> {
            public double GameTime;

            public Action Action;

            internal long Sequence;

            public readonly bool Equals(DelayedExecutionRequest other) =>
                Sequence == other.Sequence && GameTime.Equals(other.GameTime) && Action == other.Action;

            public override readonly bool Equals(object obj) => obj is DelayedExecutionRequest other && Equals(other);

            public override readonly int GetHashCode() => HashCode.Combine(Sequence, GameTime, Action);
        }

        public float? m_maxGameTimeDelta;
        public float? m_maxFixedGameTimeDelta;
        GameRuntimeServices m_runtime;

        SimulationSettings SimulationSettings => m_runtime?.SimulationSettings ?? GameRuntimeServices.Application.SimulationSettings;

        public float MaxGameTimeDelta {
            get => m_maxGameTimeDelta ?? (1f / SimulationSettings.LowFpsToTimeDeceleration);
            set => m_maxGameTimeDelta = value;
        }

        public float MaxFixedGameTimeDelta {
            get => m_maxFixedGameTimeDelta ?? (1f / SimulationSettings.LowFpsToTimeDeceleration);
            set => m_maxFixedGameTimeDelta = value;
        }

        public float DefaultFixedTimeStep = 0.05f;
        public int DefaultFixedUpdateStep = 20;

        public float GameMenuDialogTimeFactor = 0f;

        public double m_gameTime;

        public float m_gameTimeDelta;

        public float m_prevGameTimeDelta;

        public float m_gameTimeFactor = 1f;

        public float BasicGameTimeFactor { get; set; } = 1f;

        public float? m_gameTimeFactorSleep = 60f;

        readonly HashSet<DelayedExecutionRequest> m_delayedExecutionsRequests = [];
        readonly List<DelayedExecutionRequest> m_dueExecutions = [];
        long m_nextDelayedExecutionSequence;

        public SubsystemPlayers m_subsystemPlayers;

        public SubsystemUpdate m_subsystemUpdate;

        public double GameTime => m_gameTime;

        /// <summary>
        /// 当前等待执行的游戏时间回调数量，供无窗口诊断和测试使用。
        /// </summary>
        public int DelayedExecutionCount => m_delayedExecutionsRequests.Count;

        public float GameTimeDelta => m_gameTimeDelta;

        public float PreviousGameTimeDelta => m_prevGameTimeDelta;

        public float GameTimeFactor {
            get => m_gameTimeFactor;
            set => m_gameTimeFactor = Math.Clamp(value, 0f, 256f);
        }

        public float? FixedTimeStep { get; private set; }

        internal bool AreAllLivingPlayersSleeping { get; private set; }

        public virtual float CalculateGameTimeDalta() {
            if (FixedTimeStep.HasValue) {
                return MathUtils.Min(FixedTimeStep.Value, MaxFixedGameTimeDelta) * m_gameTimeFactor;
            }
            return MathUtils.Min(Time.FrameDuration, MaxGameTimeDelta) * m_gameTimeFactor;
        }

        public virtual bool IsAllPlayerLivingSleeping() {
            try {
                int numSleepingPlayers = 0;
                int numDeadPlayers = 0;
                foreach (ComponentPlayer componentPlayer in m_subsystemPlayers.ComponentPlayers) {
                    if (componentPlayer.ComponentHealth.Health == 0f) {
                        numDeadPlayers++;
                    }
                    else if (componentPlayer.ComponentSleep.SleepFactor == 1f) {
                        numSleepingPlayers++;
                    }
                }
                return numSleepingPlayers + numDeadPlayers == m_subsystemPlayers.ComponentPlayers.Count && numSleepingPlayers >= 1;
            }
            catch (Exception) {
                return false;
            }
        }

        public virtual void NextFrame() {
            NextFrame(CalculateGameTimeDalta(), true);
        }

        public virtual void NextFixedFrame(float gameTimeDelta) {
            NextFrame(Math.Max(gameTimeDelta, 0f), false);
        }

        private void NextFrame(float gameTimeDelta, bool applyFrameRules) {
            m_prevGameTimeDelta = m_gameTimeDelta;
            m_gameTimeDelta = gameTimeDelta;
            ModsManager.HookAction(
                "ChangeGameTimeDelta",
                loader => {
                    loader.ChangeGameTimeDelta(this, ref m_gameTimeDelta);
                    return false;
                }
            );
            m_gameTime += m_gameTimeDelta;
            RunDueExecutions();
            if (!applyFrameRules) {
                return;
            }
            AreAllLivingPlayersSleeping = IsAllPlayerLivingSleeping();
            if (AreAllLivingPlayersSleeping) {
                if (SimulationSettings.UseApiSleepTimeAcceleration) {
                    if (m_gameTimeFactorSleep != null) {
                        m_gameTimeFactor = m_gameTimeFactorSleep.Value;
                    }
                }
                else {
                    FixedTimeStep = DefaultFixedTimeStep;
                    m_subsystemUpdate.UpdatesPerFrame = DefaultFixedUpdateStep;
                }
            }
            else {
                FixedTimeStep = null;
                m_subsystemUpdate.UpdatesPerFrame = 1;
                if (m_gameTimeFactorSleep != null) {
                    m_gameTimeFactor = BasicGameTimeFactor;
                }
            }
            bool flag = true;
            foreach (ComponentPlayer componentPlayer2 in m_subsystemPlayers.ComponentPlayers) {
                if (!componentPlayer2.ComponentGui.IsGameMenuDialogVisible()) {
                    flag = false;
                    break;
                }
            }
            if (flag) {
                GameTimeFactor = GameMenuDialogTimeFactor;
            }
            else if (GameTimeFactor == GameMenuDialogTimeFactor) {
                GameTimeFactor = BasicGameTimeFactor;
            }
        }

        public void QueueGameTimeDelayedExecution(double gameTime, Action action) {
            // 每次排程分配独立序号，同一委托可以在同一时刻执行多次。
            m_delayedExecutionsRequests.Add(new DelayedExecutionRequest {
                GameTime = gameTime,
                Action = action,
                Sequence = ++m_nextDelayedExecutionSequence
            });
        }

        void RunDueExecutions() {
            foreach (DelayedExecutionRequest request in m_delayedExecutionsRequests) {
                if (request.GameTime >= 0 && GameTime >= request.GameTime) {
                    m_dueExecutions.Add(request);
                }
            }
            try {
                // HashSet 只负责去重和快速删除，不提供稳定遍历顺序。
                // 先按目标时间排序，再按入队序号排序，确保世界模拟在不同运行时中保持确定性。
                m_dueExecutions.Sort(static (left, right) => {
                    int timeOrder = left.GameTime.CompareTo(right.GameTime);
                    return timeOrder != 0 ? timeOrder : left.Sequence.CompareTo(right.Sequence);
                });
                // 动作可以预约下一次执行。新请求留到下一次更新。
                foreach (DelayedExecutionRequest request in m_dueExecutions) {
                    if (m_delayedExecutionsRequests.Remove(request)) {
                        request.Action();
                    }
                }
            }
            finally {
                m_dueExecutions.Clear();
            }
        }

        public bool PeriodicGameTimeEvent(double period, double offset) {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(period, 0d);
            double num = GameTime - offset;
            double num2 = Math.Floor(num / period) * period;
            if (num >= num2) {
                return num - GameTimeDelta < num2;
            }
            return false;
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(true);
            m_subsystemUpdate = Project.FindSubsystem<SubsystemUpdate>(true);
            m_runtime = GameRuntimeServices.ForProject(Project);
        }
    }
}
