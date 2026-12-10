using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class SubsystemDrawingOrderTest {
    [Fact]
    public void PreservesDrawOrderAndTheOrderOfDuplicateCommands() {
        SubsystemDrawing drawing = new();
        List<(string Name, int Order)> drawn = [];
        drawing.AddDrawable(new TestDrawable([-2, 10, 10, 30], order => drawn.Add(("first", order))));
        drawing.AddDrawable(new TestDrawable([10, -2], order => drawn.Add(("second", order))));
        drawing.AddDrawable(new TestDrawable([10, 30], order => drawn.Add(("third", order))));

        drawing.Draw(null);

        Assert.Equal(
            [("second", -2), ("first", -2), ("first", 10), ("second", 10), ("third", 10), ("first", 10), ("third", 30), ("first", 30)],
            drawn
        );
    }

    [Fact]
    public void RebuildsTheBatchForTheNextViewWhenDrawablesChangeDuringDrawing() {
        SubsystemDrawing drawing = new();
        List<string> drawn = [];
        TestDrawable toRemove = new([1], _ => drawn.Add("removed"));
        TestDrawable toAdd = new([1], _ => drawn.Add("added"));
        bool changed = false;
        drawing.AddDrawable(new TestDrawable([0], _ => {
            drawn.Add("first");
            if (!changed) {
                changed = true;
                drawing.RemoveDrawable(toRemove);
                drawing.AddDrawable(toAdd);
            }
        }));
        drawing.AddDrawable(toRemove);

        drawing.Draw(null);
        Assert.Equal(["first", "removed"], drawn);

        drawn.Clear();
        drawing.Draw(null);
        Assert.Equal(["first", "added"], drawn);
    }

    [Fact]
    public void NestedCamerasKeepTheirOwnCommandsAndDoNotReenterAnActiveCamera() {
        SubsystemDrawing drawing = new() { UpdateTimeDebug = true };
        FixedCamera outer = new(null);
        FixedCamera inner = new(null);
        List<(Camera Camera, string Drawable)> drawn = [];
        CallbackDrawable late = new(() => [1], (camera, _) => drawn.Add((camera, "late")));
        CallbackDrawable replacement = new(() => [1], (camera, _) => drawn.Add((camera, "replacement")));
        drawing.AddDrawable(new CallbackDrawable(() => [0], (camera, _) => {
            drawn.Add((camera, "first"));
            if (ReferenceEquals(camera, outer)) {
                drawing.RemoveDrawable(late);
                drawing.AddDrawable(replacement);
                drawing.Draw(inner);
            }
            else {
                drawing.Draw(outer);
                throw new InvalidOperationException("Test draw failure");
            }
        }));
        drawing.AddDrawable(late);

        drawing.Draw(outer);

        Assert.Equal([(outer, "first"), (inner, "first"), (inner, "replacement"), (outer, "late")], drawn);
        Assert.True(drawing.TryGetDebugInfoForTesting(typeof(CallbackDrawable), out DebugInfo debugInfo));
        Assert.Equal(4, debugInfo.Counter);
    }

    [Fact]
    public void DrawingOrderGettersCanChangeRegistrationAndFailIndependently() {
        SubsystemDrawing drawing = new();
        List<string> drawn = [];
        TestDrawable removed = new([2], _ => drawn.Add("removed"));
        TestDrawable added = new([2], _ => drawn.Add("added"));
        bool changed = false;
        drawing.AddDrawable(new CallbackDrawable(() => {
            if (!changed) {
                changed = true;
                drawing.RemoveDrawable(removed);
                drawing.AddDrawable(added);
            }
            return [0];
        }, (_, _) => drawn.Add("first")));
        drawing.AddDrawable(new CallbackDrawable(() => throw new InvalidOperationException("Test order failure"),
            (_, _) => drawn.Add("unexpected")));
        drawing.AddDrawable(removed);

        drawing.Draw(null);
        Assert.Equal(["first", "removed"], drawn);

        drawn.Clear();
        drawing.Draw(null);
        Assert.Equal(["first", "added"], drawn);
    }

    sealed class TestDrawable(int[] orders, Action<int> draw) : IDrawable {
        public int[] DrawOrders => orders;
        public void Draw(Camera camera, int drawOrder) => draw(drawOrder);
    }

    sealed class CallbackDrawable(Func<int[]> orders, Action<Camera, int> draw) : IDrawable {
        public int[] DrawOrders => orders();
        public void Draw(Camera camera, int drawOrder) => draw(camera, drawOrder);
    }
}
