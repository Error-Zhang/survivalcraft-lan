using Engine;
using Engine.Input;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class TouchContactOwnershipTest {
    [Fact]
    public void NewContactCannotTakeOverWhileCurrentContactIsActive() {
        TouchInputWidget widget = CreateWidget();
        Vector2 firstPosition = new(40f, 35f);
        Vector2 secondPosition = new(85f, 42f);
        Step(widget, 10d, 1, Location(11, firstPosition, TouchLocationState.Pressed));
        Step(widget, 10.125d, 2,
            Location(22, secondPosition, TouchLocationState.Pressed),
            Location(11, firstPosition, TouchLocationState.Moved));

        Assert.Equal(11, widget.TouchInput?.ContactId);
        Assert.Equal(TouchInputType.Hold, widget.TouchInput?.InputType);

        Step(widget, 11d, 3,
            Location(22, secondPosition, TouchLocationState.Moved),
            Location(11, firstPosition, TouchLocationState.Released));
        Step(widget, 11.125d, 4, Location(22, secondPosition, TouchLocationState.Moved));
        Assert.Null(widget.TouchInput);

        Step(widget, 12d, 5, Location(33, secondPosition, TouchLocationState.Pressed));
        Step(widget, 12.125d, 6, Location(33, secondPosition, TouchLocationState.Moved));
        Assert.Equal(33, widget.TouchInput?.ContactId);
    }

    [Fact]
    public void DraggingBackToOriginBeforeReleaseDoesNotProduceATap() {
        float previousDistance = SettingsManager.MinimumDragDistance;
        float previousDuration = SettingsManager.MinimumHoldDuration;
        try {
            SettingsManager.MinimumDragDistance = 10f;
            SettingsManager.MinimumHoldDuration = 0.25f;
            TouchInputWidget widget = CreateWidget();
            Vector2 origin = new(40f, 35f);
            Vector2 far = new(70f, 35f);

            Step(widget, 10d, 1, Location(11, origin, TouchLocationState.Pressed));
            Step(widget, 10.0625d, 2, Location(11, far, TouchLocationState.Moved));
            Assert.Equal(TouchInputType.Move, widget.TouchInput?.InputType);
            Step(widget, 10.125d, 3, Location(11, origin, TouchLocationState.Moved));
            Assert.Equal(TouchInputType.Move, widget.TouchInput?.InputType);
            Step(widget, 10.1875d, 4, Location(11, origin, TouchLocationState.Released));
            Assert.Null(widget.TouchInput);

            Step(widget, 11d, 5, Location(22, origin, TouchLocationState.Pressed));
            Step(widget, 11.125d, 6, Location(22, origin, TouchLocationState.Released));
            Assert.Equal(TouchInputType.Tap, widget.TouchInput?.InputType);
            Assert.Equal(22, widget.TouchInput?.ContactId);
        }
        finally {
            SettingsManager.MinimumDragDistance = previousDistance;
            SettingsManager.MinimumHoldDuration = previousDuration;
        }
    }

    [Fact]
    public void OnlyOriginalContactCanContinueViewDiggingAfterAHold() {
        ComponentInput component = new();
        TouchInput originalHold = new() { ContactId = 11, InputType = TouchInputType.Hold, Duration = 0.25f, DurationFrames = 3 };
        TouchInput originalMove = new() { ContactId = 11, InputType = TouchInputType.Move, Duration = 0.3f, DurationFrames = 4 };
        TouchInput otherMove = new() { ContactId = 22, InputType = TouchInputType.Move, Duration = 0.3f, DurationFrames = 4 };
        TouchInput otherHold = new() { ContactId = 22, InputType = TouchInputType.Hold, Duration = 0.25f, DurationFrames = 3 };

        Assert.True(component.UpdateViewHold(originalHold));
        Assert.True(component.UpdateViewHold(originalMove));
        Assert.False(component.UpdateViewHold(otherMove));
        Assert.False(component.UpdateViewHold(originalMove));

        Assert.True(component.UpdateViewHold(otherHold));
        Assert.True(component.UpdateViewHold(otherMove));
        Assert.False(component.UpdateViewHold(null));
        Assert.False(component.UpdateViewHold(otherMove));
    }

    static TouchInputWidget CreateWidget() {
        TouchInputWidget widget = new() { IsHitTestVisible = true };
        Vector2 size = new(200f, 120f);
        widget.Measure(size);
        widget.Arrange(Vector2.Zero, size);
        return widget;
    }

    static void Step(TouchInputWidget widget, double time, int frame, params TouchLocation[] touches) =>
        widget.ProcessTouchLocations(new ReadOnlyList<TouchLocation>(touches), time, frame);

    static TouchLocation Location(int id, Vector2 position, TouchLocationState state) =>
        new() { Id = id, Position = position, State = state };
}
