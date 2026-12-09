using Engine;

namespace Game.Network;

public class SubsystemWeatherPacket : Packet {
    enum WeatherCommand {
        EndPrecipitation = 1,
        StartPrecipitation,
        EndFog,
        StartFog
    }

    public override byte ID => (byte)PacketType.Weather;
    public override NetworkState MinNeedState => NetworkState.ProjectLoaded;

    public double m_precipitationStartTime;
    public double m_precipitationEndTime;
    public float m_precipitationRampTime;
    public float m_lightningIntensity;
    public int m_weatherType;
    public double m_fogStartTime;
    public double m_fogEndTime;
    public float m_fogRampTime;
    public float FogProgress;
    public bool m_hasPrecipitationSchedule;
    public bool m_hasFogSchedule;

    internal bool IsManualRequest => !m_hasPrecipitationSchedule && !m_hasFogSchedule
        && (WeatherCommand)m_weatherType is >= WeatherCommand.EndPrecipitation and <= WeatherCommand.StartFog;

    public SubsystemWeatherPacket() { }

    public SubsystemWeatherPacket(int weatherType) => m_weatherType = weatherType;

    public SubsystemWeatherPacket(double start, double end, float lightning, float ramp) {
        m_precipitationStartTime = start;
        m_precipitationEndTime = end;
        m_lightningIntensity = lightning;
        m_precipitationRampTime = ramp;
        m_hasPrecipitationSchedule = true;
    }

    public SubsystemWeatherPacket(double start, float ramp, double end, float progress) {
        m_fogStartTime = start;
        m_fogRampTime = ramp;
        m_fogEndTime = end;
        FogProgress = progress;
        m_hasFogSchedule = true;
    }

    public override void Serialize(PacketSerializer archive) {
        archive.Value(ref m_hasPrecipitationSchedule);
        archive.Value(ref m_hasFogSchedule);
        archive.Value(ref m_precipitationStartTime);
        archive.Value(ref m_precipitationEndTime);
        archive.Value(ref m_precipitationRampTime);
        archive.Value(ref m_lightningIntensity);
        archive.Value(ref m_weatherType);
        archive.Value(ref m_fogStartTime);
        archive.Value(ref m_fogRampTime);
        archive.Value(ref m_fogEndTime);
        archive.Value(ref FogProgress);
    }

    public override void Handle(bool isServer) {
        SubsystemWeather weather = GameManager.Project?.FindSubsystem<SubsystemWeather>();
        if (weather == null) {
            return;
        }
        if (!isServer) {
            TryApplySchedules(weather);
            return;
        }

        if (!IsManualRequest || From?.GetPlayerData() == null
            || GameManager.Project.FindSubsystem<SubsystemGameInfo>()?.WorldSettings?.Rules.GameMode != GameMode.Creative) {
            return;
        }

        // 主机应用操作后发布完整时间表。客户端根据同一世界时钟计算天气阶段。
        switch ((WeatherCommand)m_weatherType) {
            case WeatherCommand.EndPrecipitation:
                weather.ManualPrecipitationEnd();
                break;
            case WeatherCommand.StartPrecipitation:
                weather.ManualPrecipitationStart();
                break;
            case WeatherCommand.EndFog:
                weather.ManualFogEnd();
                break;
            case WeatherCommand.StartFog:
                weather.ManualFogStart();
                break;
        }
    }

    internal bool TryApplySchedules(SubsystemWeather weather) {
        if (m_weatherType != 0 || (!m_hasPrecipitationSchedule && !m_hasFogSchedule)) {
            return false;
        }
        if (m_hasPrecipitationSchedule && (!IsValidInterval(m_precipitationStartTime, m_precipitationEndTime, m_precipitationRampTime)
            || !float.IsFinite(m_lightningIntensity) || m_lightningIntensity < 0f)) {
            return false;
        }
        if (m_hasFogSchedule && (!IsValidInterval(m_fogStartTime, m_fogEndTime, m_fogRampTime) || !float.IsFinite(FogProgress))) {
            return false;
        }

        if (m_hasPrecipitationSchedule) {
            weather.m_precipitationStartTime = m_precipitationStartTime;
            weather.m_precipitationEndTime = m_precipitationEndTime;
            weather.m_precipitationRampTime = m_precipitationRampTime;
            weather.m_lightningIntensity = m_lightningIntensity;
        }
        if (m_hasFogSchedule) {
            weather.m_fogStartTime = m_fogStartTime;
            weather.m_fogEndTime = m_fogEndTime;
            weather.m_fogRampTime = m_fogRampTime;
            weather.FogProgress = MathUtils.Saturate(FogProgress);
        }
        return true;
    }

    static bool IsValidInterval(double start, double end, float ramp) =>
        double.IsFinite(start) && end >= start && float.IsFinite(ramp) && ramp > 0f;
}
