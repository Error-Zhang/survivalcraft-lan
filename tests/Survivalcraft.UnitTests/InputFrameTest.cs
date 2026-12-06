using System.Reflection;
using Engine;
using Engine.Input;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class InputFrameTest {
    [Fact]
    public void FrameClearsBothMouseWheelAxes() {
        FieldInfo windowState = typeof(Window).GetField("m_state", BindingFlags.Static | BindingFlags.NonPublic)!;
        object? previousState = windowState.GetValue(null);
        try {
            windowState.SetValue(null, Enum.Parse(windowState.FieldType, "Active"));
            Mouse.Clear();
            Mouse.ProcessMouseWheelXY(new Vector2(-1, 2));
            Assert.Equal(-120, Mouse.MouseWheelMovementX);
            Assert.Equal(240, Mouse.MouseWheelMovement);

            typeof(Mouse).GetMethod("AfterFrame", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);

            Assert.Equal(0, Mouse.MouseWheelMovementX);
            Assert.Equal(0, Mouse.MouseWheelMovement);
        }
        finally {
            Mouse.Clear();
            windowState.SetValue(null, previousState);
        }
    }

    [Fact]
    public void FrameRemovesAllReleasedTouches() {
        FieldInfo windowState = typeof(Window).GetField("m_state", BindingFlags.Static | BindingFlags.NonPublic)!;
        object? previousState = windowState.GetValue(null);
        bool wasTouched = Touch.IsTouched;
        try {
            windowState.SetValue(null, Enum.Parse(windowState.FieldType, "Active"));
            Touch.Clear();
            MethodInfo afterFrame = typeof(Touch).GetMethod("AfterFrame", BindingFlags.Static | BindingFlags.NonPublic)!;
            Touch.ProcessTouchPressed(1, Vector2.Zero);
            Touch.ProcessTouchPressed(2, Vector2.One);
            afterFrame.Invoke(null, null);
            Touch.ProcessTouchReleased(1, Vector2.Zero);
            Touch.ProcessTouchReleased(2, Vector2.One);
            Assert.Equal(2, Touch.TouchLocations.Count);

            afterFrame.Invoke(null, null);

            Assert.Equal(0, Touch.TouchLocations.Count);
        }
        finally {
            Touch.Clear();
            Touch.IsTouched = wasTouched;
            windowState.SetValue(null, previousState);
        }
    }

    [Fact]
    public void ReconnectedGamepadStartsWithNoPriorButtonsOrTriggers() {
        const int slot = 3;
        MethodInfo setConnection = typeof(GamePad).GetMethod("SetConnectionState", BindingFlags.Static | BindingFlags.NonPublic)!;
        Array states = (Array)typeof(GamePad).GetField("m_states", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        object state = states.GetValue(slot)!;
        Type type = state.GetType();
        bool[] buttons = (bool[])type.GetField("Buttons")!.GetValue(state)!;
        float[] triggers = (float[])type.GetField("Triggers")!.GetValue(state)!;
        float[] lastTriggers = (float[])type.GetField("LastTriggers")!.GetValue(state)!;
        try {
            setConnection.Invoke(null, [slot, true]);
            buttons[(int)GamePadButton.A] = true;
            triggers[(int)GamePadTrigger.Left] = 1f;
            lastTriggers[(int)GamePadTrigger.Left] = 1f;
            Assert.True(GamePad.IsButtonDown(slot, GamePadButton.A));

            setConnection.Invoke(null, [slot, false]);
            setConnection.Invoke(null, [slot, true]);

            Assert.False(GamePad.IsButtonDown(slot, GamePadButton.A));
            Assert.False(GamePad.IsTriggerDown(slot, GamePadTrigger.Left));
            Assert.False(GamePad.IsTriggerDownOnce(slot, GamePadTrigger.Left));
        }
        finally {
            setConnection.Invoke(null, [slot, false]);
        }
    }
}
