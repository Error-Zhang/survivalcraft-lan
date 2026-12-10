using System.Reflection;
using Engine;
using Engine.Graphics;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class ModelViewPreparationTest {
    [Fact]
    public void VisibilityCanRemoveAndAddModelsWithoutChangingTheCurrentViewSnapshot() {
        RecordingRenderer renderer = new();
        Camera firstView = new FixedCamera(null);
        Camera secondView = new FixedCamera(null);
        ProbeModel first = CreateModel(0);
        ProbeModel removed = CreateModel(1);
        ProbeModel added = CreateModel(2);
        renderer.OnEntityAdded(first.Entity);
        renderer.OnEntityAdded(removed.Entity);
        first.Visibility = camera => {
            if (camera == firstView) {
                renderer.OnEntityRemoved(removed.Entity);
                renderer.OnEntityAdded(added.Entity);
                renderer.PrepareModelsForView(secondView);
            }
            return true;
        };

        renderer.PrepareModelsForView(firstView);

        Assert.Equal([first], renderer.Prepared);
        Assert.Equal(0, removed.VisibilityCalls);
        Assert.Equal(0, added.VisibilityCalls);
        renderer.Prepared.Clear();

        renderer.PrepareModelsForView(secondView);

        Assert.Equal([first, added], renderer.Prepared);
        Assert.Equal(1, added.VisibilityCalls);
    }

    [Fact]
    public void ReusedSortMatchesExistingTieOrderAndUpdatesWhenVisibilityOrOrderChanges() {
        RecordingRenderer renderer = new();
        Camera firstView = new FixedCamera(null);
        Camera secondView = new FixedCamera(null);
        ProbeModel[] models = Enumerable.Range(0, 33).Select(i => CreateModel(i % 3)).ToArray();
        foreach (ProbeModel model in models) {
            renderer.OnEntityAdded(model.Entity);
        }

        ProbeModel[] expected = OriginalOrder(models);
        renderer.PrepareModelsForView(firstView);
        Assert.Equal(expected, renderer.Prepared);
        renderer.Prepared.Clear();

        renderer.PrepareModelsForView(secondView);
        Assert.Equal(expected, renderer.Prepared);
        Assert.All(models, model => Assert.Equal(2, model.VisibilityCalls));
        renderer.Prepared.Clear();

        models[^1].Visibility = view => view == firstView;
        models[0].PrepareOrder = int.MaxValue;
        models[1].PrepareOrder = int.MinValue;
        renderer.PrepareModelsForView(secondView);

        Assert.Equal(OriginalOrder(models[..^1]), renderer.Prepared);
        Assert.Same(models[1], renderer.Prepared[0]);
        Assert.Same(models[0], renderer.Prepared[^1]);
    }

    [Fact]
    public void RenderPassQueuesKeepTheirPreparationOrderAndDropRemovedModels() {
        RecordingRenderer renderer = new();
        ProbeModel earlierTransparent = CreateModel(0, ModelRenderingMode.TransparentAfterWater);
        ProbeModel removed = CreateModel(1, ModelRenderingMode.Solid);
        ProbeModel alphaThreshold = CreateModel(2, ModelRenderingMode.AlphaThreshold);
        ProbeModel beforeWater = CreateModel(3, ModelRenderingMode.TransparentBeforeWater);
        ProbeModel laterTransparent = CreateModel(4, ModelRenderingMode.TransparentAfterWater);
        foreach (ProbeModel model in new[] { laterTransparent, beforeWater, removed, alphaThreshold, earlierTransparent }) {
            renderer.OnEntityAdded(model.Entity);
        }
        renderer.WhenPrepared = model => {
            if (model == alphaThreshold) {
                renderer.OnEntityRemoved(removed.Entity);
            }
        };

        renderer.PrepareModelsForView(new FixedCamera(null));

        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        List<SubsystemModelsRenderer.ModelData>[] passes =
            (List<SubsystemModelsRenderer.ModelData>[])typeof(SubsystemModelsRenderer).GetField("m_modelsToDraw", Flags).GetValue(renderer);
        Assert.Empty(passes[(int)ModelRenderingMode.Solid]);
        Assert.Same(alphaThreshold, Assert.Single(passes[(int)ModelRenderingMode.AlphaThreshold]).ComponentModel);
        Assert.Same(beforeWater, Assert.Single(passes[(int)ModelRenderingMode.TransparentBeforeWater]).ComponentModel);
        Assert.Equal([earlierTransparent, laterTransparent],
            passes[(int)ModelRenderingMode.TransparentAfterWater].Select(data => data.ComponentModel));
    }

    static ProbeModel[] OriginalOrder(IEnumerable<ProbeModel> models) {
        List<ProbeModel> sorted = models.ToList();
        sorted.Sort(static (first, second) => first.PrepareOrder.CompareTo(second.PrepareOrder));
        return sorted.ToArray();
    }

    static ProbeModel CreateModel(int prepareOrder, ModelRenderingMode mode = ModelRenderingMode.Solid) {
        ProbeModel model = new() { m_model = new Model(), PrepareOrder = prepareOrder, RenderingMode = mode };
        model.m_entity = new Entity();
        model.m_entity.SetComponentsForTesting([model]);
        return model;
    }

    sealed class RecordingRenderer : SubsystemModelsRenderer {
        public RecordingRenderer() => m_subsystemSky = new SubsystemSky { SkyLightIntensity = 1f };

        public List<ComponentModel> Prepared { get; } = [];
        public Action<ComponentModel> WhenPrepared { get; set; }

        public override void PrepareModel(ModelData modelData, Camera camera) {
            Prepared.Add(modelData.ComponentModel);
            WhenPrepared?.Invoke(modelData.ComponentModel);
        }
    }

    sealed class ProbeModel : ComponentModel {
        public Func<Camera, bool> Visibility { get; set; }
        public int VisibilityCalls { get; private set; }

        public override void CalculateIsVisible(Camera camera) {
            VisibilityCalls++;
            IsVisibleForCamera = Visibility?.Invoke(camera) ?? true;
        }
    }
}
