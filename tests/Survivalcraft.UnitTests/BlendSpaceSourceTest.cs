using Engine;
using Engine.Animation;
using Engine.Graphics;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class BlendSpaceSourceTest {
    [Fact]
    public void PublicTwoDimensionalLookupReturnsIndependentResultArrays() {
        using Model model = CreateModel();
        BlendSpaceSource source = CreateSource(model);

        (int[] firstIndices, float[] firstWeights) = source.FindBlendSamples2D(0.5f, 0f);
        (int[] secondIndices, float[] secondWeights) = source.FindBlendSamples2D(0f, 0f);

        Assert.NotSame(firstIndices, secondIndices);
        Assert.NotSame(firstWeights, secondWeights);
        Assert.Equal(2, firstIndices.Length);
        Assert.Equal(0.5f, firstWeights[0], 3);
        Assert.Equal(0.5f, firstWeights[1], 3);
        Assert.Single(secondIndices);
        Assert.Equal(0, secondIndices[0]);
        Assert.Single(secondWeights);
        Assert.Equal(1f, secondWeights[0]);
    }

    [Fact]
    public void TwoDimensionalSamplingUsesThePreallocatedResultWithoutChangingTheBlend() {
        using Model model = CreateModel();
        BlendSpaceSource source = CreateSource(model);
        Matrix?[] pose = new Matrix?[1];

        source.SampleTransformsWithParam2D(pose, model, 0.5f, 0f);

        Assert.Equal(5f, pose[0]!.Value.Translation.X, 3);
    }

    [Fact]
    public void TwoDimensionalSamplingOnOneDimensionalSourceIsIgnored() {
        using Model model = CreateModel();
        BlendSpaceSource source = new(
            new AnimationBlendSpaceDefinition {
                Samples = [new AnimationBlendSample { Value = 0f, AnimationName = "A" }]
            },
            model
        );
        Matrix?[] pose = new Matrix?[1];

        source.SampleTransformsWithParam2D(pose, model, 0f, 0f);

        Assert.Null(pose[0]);
    }

    static BlendSpaceSource CreateSource(Model model) => new(
        new AnimationBlendSpaceDefinition2D {
            Samples = [
                new AnimationBlendSample2D { ValueX = 0f, ValueY = 0f, AnimationName = "A" },
                new AnimationBlendSample2D { ValueX = 1f, ValueY = 0f, AnimationName = "B" }
            ]
        },
        model
    );

    static Model CreateModel() {
        Model model = new();
        model.NewBone("Root", Matrix.Identity, null);
        model.Animations.Add(new ModelAnimation {
            Name = "A",
            Duration = 1f,
            Channels = [CreateTranslationChannel("Root", 0f)]
        });
        model.Animations.Add(new ModelAnimation {
            Name = "B",
            Duration = 1f,
            Channels = [CreateTranslationChannel("Root", 10f)]
        });
        return model;
    }

    static ModelAnimation.AnimationChannel CreateTranslationChannel(string boneName, float x) => new() {
        TargetBoneName = boneName,
        Property = ModelAnimation.AnimationProperty.Translation,
        Sampler = new ModelAnimation.AnimationSampler {
            KeyTimes = [0f],
            Translations = [new Vector3(x, 0f, 0f)]
        }
    };
}
