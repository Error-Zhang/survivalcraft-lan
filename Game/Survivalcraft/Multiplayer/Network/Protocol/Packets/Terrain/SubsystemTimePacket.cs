namespace Game.Network;

public class SubsystemTimePacket : Packet {
    enum Operation : byte {
        ClockSnapshot = 1,
        AdvanceDayPhase,
        DayPhaseOffset
    }

    byte m_operation;
    double m_totalElapsedTime;
    double m_dayPhaseOffset;
    float m_timeOfYear;

    public override byte ID => (byte)PacketType.Time;
    public override NetworkState MinNeedState => NetworkState.Playing;

    internal bool IsPhaseRequest => (Operation)m_operation == Operation.AdvanceDayPhase;

    internal static SubsystemTimePacket CreateClockSnapshot(double time, double offset, float timeOfYear) =>
        new() { m_operation = (byte)Operation.ClockSnapshot, m_totalElapsedTime = time, m_dayPhaseOffset = offset, m_timeOfYear = timeOfYear };

    internal static SubsystemTimePacket CreatePhaseRequest() =>
        new() { m_operation = (byte)Operation.AdvanceDayPhase };

    internal static SubsystemTimePacket CreatePhaseOffset(double offset) =>
        new() { m_operation = (byte)Operation.DayPhaseOffset, m_dayPhaseOffset = offset };

    public override void Serialize(PacketSerializer archive) {
        archive.Value(ref m_operation);
        switch ((Operation)m_operation) {
            case Operation.ClockSnapshot:
                archive.Value(ref m_totalElapsedTime);
                archive.Value(ref m_dayPhaseOffset);
                archive.Value(ref m_timeOfYear);
                break;
            case Operation.DayPhaseOffset:
                archive.Value(ref m_dayPhaseOffset);
                break;
        }
    }

    public override void Handle(bool isServer) {
        SubsystemGameInfo gameInfo = GameManager.Project?.FindSubsystem<SubsystemGameInfo>();
        if (gameInfo?.TimeOfDay == null) {
            return;
        }
        if (!isServer) {
            TryApplyToClient(gameInfo, GameManager.Project.FindSubsystem<SubsystemTime>());
            return;
        }

        if (!IsPhaseRequest || From?.GetPlayerData() == null || gameInfo.WorldSettings?.Rules.GameMode != GameMode.Creative) {
            return;
        }
        // 客户端只请求切换。主机基于自己的世界时钟选择下一阶段。
        if (gameInfo.TimeOfDay.AdvanceToNextPhase() != null) {
            NetworkManager.Queue(CreatePhaseOffset(gameInfo.TimeOfDay.TimeOfDayOffset));
        }
    }

    internal bool TryApplyToClient(SubsystemGameInfo gameInfo, SubsystemTime subsystemTime) {
        if (!double.IsFinite(m_dayPhaseOffset) || gameInfo.TimeOfDay == null) {
            return false;
        }

        switch ((Operation)m_operation) {
            case Operation.DayPhaseOffset:
                gameInfo.TimeOfDay.TimeOfDayOffset = m_dayPhaseOffset;
                return true;
            case Operation.ClockSnapshot when double.IsFinite(m_totalElapsedTime) && float.IsFinite(m_timeOfYear)
                && gameInfo.WorldSettings != null:
                gameInfo.TotalElapsedGameTime = m_totalElapsedTime;
                gameInfo.TimeOfDay.TimeOfDayOffset = m_dayPhaseOffset;
                gameInfo.WorldSettings.EnvironmentRules.TimeOfYear = m_timeOfYear;
                if (subsystemTime != null) {
                    subsystemTime.m_gameTime = m_totalElapsedTime;
                }
                return true;
            default:
                return false;
        }
    }
}
