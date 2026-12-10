using Game;
using Game.Network;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class WeatherNetworkScheduleTest {
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ManualCommandsAreSeparateFromScheduleSnapshots(int command) {
        SubsystemWeatherPacket request = new(command);
        Assert.True(request.IsManualRequest);
        Assert.False(request.TryApplySchedules(new SubsystemWeather()));

        SubsystemWeatherPacket schedule = new(start: 10d, ramp: 3f, end: 30d, progress: 0.25f);
        Assert.False(schedule.IsManualRequest);
        Assert.False(new SubsystemWeatherPacket(0).IsManualRequest);
        Assert.False(new SubsystemWeatherPacket(5).IsManualRequest);
    }

    [Fact]
    public void SnapshotRoundTripAppliesOpenEndedSchedulesAndFogProgress() {
        SubsystemWeatherPacket sent = new(start: 20d, end: double.PositiveInfinity, lightning: 1.25f, ramp: 4f) {
            m_hasFogSchedule = true,
            m_fogStartTime = 24d,
            m_fogEndTime = double.PositiveInfinity,
            m_fogRampTime = 3f,
            FogProgress = 0.625f
        };
        using PacketStreamWriter writer = new();
        sent.Serialize(new PacketSerializer(writer));
        using PacketStreamReader reader = new(writer.Data());
        SubsystemWeatherPacket received = new();
        received.Serialize(new PacketSerializer(reader));
        SubsystemWeather weather = new();

        Assert.False(received.IsManualRequest);
        Assert.True(received.TryApplySchedules(weather));
        Assert.Equal((20d, double.PositiveInfinity, 4f, 1.25f), ReadPrecipitation(weather));
        Assert.Equal((24d, 3f, double.PositiveInfinity, 0.625f), ReadFog(weather));
    }

    [Theory]
    [InlineData(double.NaN, 32d, 3f, 0.5f)]
    [InlineData(24d, 12d, 3f, 0.5f)]
    [InlineData(24d, double.NegativeInfinity, 3f, 0.5f)]
    [InlineData(24d, 32d, 0f, 0.5f)]
    [InlineData(24d, 32d, float.PositiveInfinity, 0.5f)]
    [InlineData(24d, 32d, 3f, float.NaN)]
    public void InvalidFogScheduleLeavesBothSchedulesIntact(double start, double end, float ramp, float progress) {
        SubsystemWeather weather = new() {
            m_precipitationStartTime = 7d,
            m_precipitationEndTime = 21d,
            m_precipitationRampTime = 6f,
            m_lightningIntensity = 0.5f,
            m_fogStartTime = 8d,
            m_fogEndTime = 16d,
            m_fogRampTime = 5f,
            FogProgress = 0.125f
        };
        var precipitationBefore = ReadPrecipitation(weather);
        var fogBefore = ReadFog(weather);
        SubsystemWeatherPacket snapshot = new(start: 20d, end: 30d, lightning: 1f, ramp: 4f) {
            m_hasFogSchedule = true,
            m_fogStartTime = start,
            m_fogEndTime = end,
            m_fogRampTime = ramp,
            FogProgress = progress
        };

        Assert.False(snapshot.TryApplySchedules(weather));
        Assert.Equal(precipitationBefore, ReadPrecipitation(weather));
        Assert.Equal(fogBefore, ReadFog(weather));
    }

    [Theory]
    [InlineData(-0.25f, 0f)]
    [InlineData(1.25f, 1f)]
    public void FiniteFogProgressIsClampedWhenApplied(float progress, float expected) {
        SubsystemWeather weather = new();
        SubsystemWeatherPacket fog = new(start: 10d, ramp: 3f, end: 30d, progress: progress);

        Assert.True(fog.TryApplySchedules(weather));
        Assert.Equal(expected, weather.FogProgress);
    }

    [Fact]
    public void ManualFogStartAndEndPublishCurrentProgress() {
        const string hookName = nameof(ModLoader.OnNetworkFogChanged);
        ModsManager.TryGetHook(hookName, out ModsManager.ModHook previousHook);
        Func<bool> previousClient = NetworkManager.IsClientRunningFunc;
        RecordingFogHook observer = new();
        ModsManager.ModHook hook = new(hookName);
        hook.Add(observer);
        SubsystemGameInfo gameInfo = new() { TotalElapsedGameTime = 40d };
        SubsystemWeather weather = new() { m_subsystemGameInfo = gameInfo, FogProgress = 0.75f };
        try {
            NetworkManager.IsClientRunningFunc = static () => false;
            ModsManager.SetHookForTesting(hookName, hook);
            weather.ManualFogStart();

            Assert.Equal((40d, 3f, double.PositiveInfinity, 0f), Assert.Single(observer.Published));

            gameInfo.TotalElapsedGameTime = 43d;
            weather.FogProgress = 0.375f;
            weather.ManualFogEnd();

            Assert.Equal(2, observer.Published.Count);
            Assert.Equal((40d, 3f, 46d, 0.375f), observer.Published[1]);
            Assert.Equal(ReadFog(weather), observer.Published[1]);
        }
        finally {
            NetworkManager.IsClientRunningFunc = previousClient;
            if (previousHook == null) {
                ModsManager.RemoveHookForTesting(hookName);
            }
            else {
                ModsManager.SetHookForTesting(hookName, previousHook);
            }
        }
    }

    static (double Start, double End, float Ramp, float Lightning) ReadPrecipitation(SubsystemWeather weather) =>
        (weather.m_precipitationStartTime, weather.m_precipitationEndTime, weather.m_precipitationRampTime, weather.m_lightningIntensity);

    static (double Start, float Ramp, double End, float Progress) ReadFog(SubsystemWeather weather) =>
        (weather.m_fogStartTime, weather.m_fogRampTime, weather.m_fogEndTime, weather.FogProgress);

    sealed class RecordingFogHook : ModLoader {
        public List<(double Start, float Ramp, double End, float Progress)> Published { get; } = [];

        public override void OnNetworkFogChanged(double startTime, float rampTime, double endTime, float progress) =>
            Published.Add((startTime, rampTime, endTime, progress));
    }
}
