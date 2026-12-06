using Engine;
using Engine.Serialization;
using Xunit;

namespace Survivalcraft.UnitTests;

public class FloatCurveTest {
    [Fact]
    public void SamplesCopiedKnotsAndUsesLastValueAtDuplicateCoordinates() {
        Vector2[] points = [new(-1f, 0f), new(0f, 2f), new(0f, 4f), new(1f, 6f)];
        FloatCurve curve = new(points);
        points[3] = new Vector2(1f, 100f);

        Assert.Equal(0f, curve.Sample(-2f));
        Assert.Equal(4f, curve.Sample(0f));
        Assert.Equal(5f, curve.Sample(0.5f));
        Assert.Equal(6f, curve.Sample(2f));
        Assert.Equal(0f, default(FloatCurve).Sample(0.5f));

        string text = HumanReadableConverter.ConvertToString(curve);
        FloatCurve restored = HumanReadableConverter.ConvertFromString<FloatCurve>(text);
        Assert.Equal(curve.Sample(0.5f), restored.Sample(0.5f));
    }
}
