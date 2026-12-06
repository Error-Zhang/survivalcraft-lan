using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class FixedPlayerInputBufferTest {
    [Fact]
    public void HoldsLatestMovementAndConsumesDisplacementsAndActionEdgesOnlyOnce() {
        FixedPlayerInputBuffer buffer = new();
        PlayerInput first = default;
        first.Move = Vector3.UnitX;
        first.Jump = true;
        first.Look = new Vector2(3f, 2f);
        first.VrMove = Vector3.UnitX;
        first.VrLook = new Vector2(0.25f, 0.5f);
        PlayerInput second = default;
        second.Move = Vector3.UnitZ;
        second.Sprint = true;
        second.ToggleMount = true;
        second.Look = new Vector2(2f, -3f);
        second.VrMove = Vector3.UnitZ;
        second.VrLook = new Vector2(0.5f, -0.5f);

        buffer.Publish(first, 0.125f);
        buffer.Publish(second, 0.125f);

        FixedPlayerInput input = buffer.Consume();
        Assert.Equal(Vector3.UnitZ, input.Move);
        Assert.True(input.Sprint);
        Assert.Equal(new Vector2(0.625f, -0.125f), input.LookDelta);
        Assert.Equal(Vector3.UnitX + Vector3.UnitZ, input.VrMove);
        Assert.Equal(new Vector2(0.75f, -0.5f), input.VrLook);
        Assert.Equal(FixedPlayerInputActions.Jump, input.Actions);

        input = buffer.Consume();
        Assert.Equal(Vector3.UnitZ, input.Move);
        Assert.Equal(Vector2.Zero, input.LookDelta);
        Assert.Equal(Vector3.Zero, input.VrMove);
        Assert.Equal(new Vector2(0f, -0.5f), input.VrLook);
        Assert.Equal(FixedPlayerInputActions.ToggleMount, input.Actions);
        Assert.Equal(FixedPlayerInputActions.None, buffer.Consume().Actions);
    }

    [Fact]
    public void ConsecutiveFramesKeepRepeatedEdgesAndClearDropsCancelledInput() {
        FixedPlayerInputBuffer buffer = new();
        PlayerInput input = default;
        input.Jump = true;
        buffer.Publish(input, 0f);
        buffer.Publish(input, 0f);
        Assert.Equal(FixedPlayerInputActions.Jump, buffer.Consume().Actions);
        Assert.Equal(FixedPlayerInputActions.Jump, buffer.Consume().Actions);

        input.Move = Vector3.UnitX;
        input.Look = new Vector2(1f, 1f);
        buffer.Publish(input, 0.125f);
        buffer.Clear();

        Assert.Equal(default, buffer.Consume());
    }
}
