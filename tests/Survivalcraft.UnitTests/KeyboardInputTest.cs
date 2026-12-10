using Engine.Input;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class KeyboardInputTest {
    [Fact]
    public void GetInputDrainsCharactersThroughTheOwnedQueue() {
        Assert.Equal(string.Empty, KeyboardInput.GetInput());

        KeyboardInput.AppendCharacter('甲');
        KeyboardInput.AppendCharacter('B');

        Assert.Equal("甲B", KeyboardInput.GetInput());
        Assert.Equal(string.Empty, KeyboardInput.GetInput());
    }
}
