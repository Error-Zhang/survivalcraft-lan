using System.Globalization;
using System.Text;
using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ProfilerFormattingTest {
    [Theory]
    [InlineData(0.1875f, "187.500ms")]
    [InlineData(-0.00125f, "-1.250ms")]
    [InlineData(0f, "0.000ms")]
    [InlineData(float.PositiveInfinity, "Infinityms")]
    [InlineData(float.NegativeInfinity, "-Infinityms")]
    [InlineData(float.NaN, "NaNms")]
    [InlineData(1E+17f, "NumberTooLargems")]
    public void FixedMillisecondDisplayIsCultureIndependent(float seconds, string expected) {
        CultureInfo original = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            StringBuilder text = new("previous ");

            Profiler.FormatTimeSimple(text, seconds);

            Assert.Equal("previous " + expected, text.ToString());
        }
        finally {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData(1.125f, "1.12s")]
    [InlineData(0.1875f, "188ms")]
    [InlineData(0.0625f, "62.5ms")]
    [InlineData(0.0078125f, "7.81ms")]
    [InlineData(0.00025f, "250us")]
    [InlineData(5E-8f, "50.0ns")]
    [InlineData(0f, "0.00ns")]
    public void SelectsTimeUnitAndRoundsTheEntireNumber(float seconds, string expected) {
        StringBuilder text = new();

        Profiler.FormatTime(text, seconds);

        Assert.Equal(expected, text.ToString());
    }

    [Fact]
    public void DisabledProfilerCanBeDisposedAsANoop() {
        bool previous = Profiler.Enabled;
        try {
            Profiler.Enabled = false;
            using Profiler profiler = new("disabled");
        }
        finally {
            Profiler.Enabled = previous;
        }
    }
}
