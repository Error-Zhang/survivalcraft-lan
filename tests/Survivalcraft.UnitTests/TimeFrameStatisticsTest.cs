using System.Reflection;
using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimeFrameStatisticsCollection {
    public const string Name = "Time frame statistics";
}

[Collection(TimeFrameStatisticsCollection.Name)]
public sealed class TimeFrameStatisticsTest {
    static readonly MethodInfo s_beforeFrame = typeof(Time).GetMethod("BeforeFrame", BindingFlags.Static | BindingFlags.NonPublic)!;
    static readonly FieldInfo s_fpsStartTime = typeof(Time).GetField("m_fpsStartTime", BindingFlags.Static | BindingFlags.NonPublic)!;
    static readonly FieldInfo s_fpsStartFrameIndex = typeof(Time).GetField("m_fpsStartFrameIndex", BindingFlags.Static | BindingFlags.NonPublic)!;
    static readonly FieldInfo s_frameStartTime = typeof(Time).GetField("<FrameStartTime>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)!;
    static readonly FieldInfo s_previousFrameStartTime = typeof(Time).GetField("<PreviousFrameStartTime>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)!;
    static readonly FieldInfo s_frameDuration = typeof(Time).GetField("<FrameDuration>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)!;
    static readonly FieldInfo s_previousFrameDuration = typeof(Time).GetField("<PreviousFrameDuration>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)!;

    [Fact]
    public void StartupWithoutACompletedFrameDoesNotProduceNonFiniteAverages() {
        FieldInfo[] fields = [
            s_fpsStartTime,
            s_fpsStartFrameIndex,
            s_frameStartTime,
            s_previousFrameStartTime,
            s_frameDuration,
            s_previousFrameDuration
        ];
        object[] values = fields.Select(field => field.GetValue(null)).ToArray();
        try {
            s_fpsStartTime.SetValue(null, Time.RealTime - 2d);
            s_fpsStartFrameIndex.SetValue(null, Time.FrameIndex);
            s_beforeFrame.Invoke(null, null);

            Assert.True(float.IsFinite(Time.AverageFrameDuration));
            Assert.True(float.IsFinite(Time.AverageCpuFrameDuration));
        }
        finally {
            for (int index = 0; index < fields.Length; index++) {
                fields[index].SetValue(null, values[index]);
            }
        }
    }

    [Fact]
    public void PeriodicEventRejectsNonPositivePeriod() {
        Assert.Throws<ArgumentOutOfRangeException>(() => Time.PeriodicEvent(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Time.PeriodicEvent(-1, 0));
    }
}
