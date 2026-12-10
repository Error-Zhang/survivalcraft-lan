using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class MultiMouseStateTest
{
    [Fact]
    public void AfterFrameClearsTransientMovementAndWheelState()
    {
        MultiMouse.Clear();
        try
        {
            MultiMouse.MouseMovement(0, new Point2(3, -2));
            MultiMouse.MouseWheelMovement(0, 4);

            MultiMouse.AfterFrame();

            Assert.Equal(Point2.Zero, MultiMouse.MouseMovement(0));
            Assert.Equal(0, MultiMouse.MouseWheelMovement(0));
        }
        finally
        {
            MultiMouse.Clear();
        }
    }

    [Fact]
    public void InvalidMouseSlotIsRejectedExplicitly()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiMouse.IsConnected(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiMouse.IsConnected(4));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiKeyboard.IsConnected(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiKeyboard.IsConnected(4));
    }
}
