using System.Globalization;
using System.Text.Json;
using Engine.Serialization;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class PrimitiveConverterTest {
    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    public void DateTimeRoundTripPreservesTicksAndKind(DateTimeKind kind) {
        DateTime original = new DateTime(2026, 1, 17, 14, 35, 20, kind).AddTicks(37);

        string text = HumanReadableConverter.ConvertToString(original);
        DateTime restored = HumanReadableConverter.ConvertFromString<DateTime>(text);

        Assert.Equal(original.Ticks, restored.Ticks);
        Assert.Equal(kind, restored.Kind);
        Assert.Equal(original.ToString("O", CultureInfo.InvariantCulture), text);
    }

    [Fact]
    public void SignedByteRoundTripCoversItsFullRange() {
        Assert.True(HumanReadableConverter.IsTypeSupported(typeof(sbyte)));
        Assert.Equal("-128", HumanReadableConverter.ConvertToString(sbyte.MinValue));
        Assert.Equal("127", HumanReadableConverter.ConvertToString(sbyte.MaxValue));
        for (int i = sbyte.MinValue; i <= sbyte.MaxValue; i++) {
            sbyte value = (sbyte)i;
            Assert.Equal(value, HumanReadableConverter.ConvertFromString<sbyte>(HumanReadableConverter.ConvertToString(value)));
        }

        Assert.False(HumanReadableConverter.TryConvertFromString<sbyte>("128", out _));
    }

    [Fact]
    public void DecimalAcceptsTheRawJsonExponentUsingInvariantCulture() {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        try {
            using JsonDocument json = JsonDocument.Parse("1.25e-12");
            decimal value = HumanReadableConverter.ConvertFromString<decimal>(json.RootElement.GetRawText());
            Assert.Equal(0.00000000000125m, value);
            Assert.Equal("0.00000000000125", HumanReadableConverter.ConvertToString(value));
            Assert.Equal(decimal.MaxValue,
                HumanReadableConverter.ConvertFromString<decimal>(HumanReadableConverter.ConvertToString(decimal.MaxValue)));
        }
        finally {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void CharRequiresExactlyOneUtf16CodeUnit() {
        Assert.Equal('中', HumanReadableConverter.ConvertFromString<char>(HumanReadableConverter.ConvertToString('中')));
        Assert.Equal(' ', HumanReadableConverter.ConvertFromString<char>(" "));
        Assert.False(HumanReadableConverter.TryConvertFromString<char>("", out _));
        Assert.False(HumanReadableConverter.TryConvertFromString<char>("ab", out _));
    }
}
