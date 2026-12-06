using Engine;
using Engine.Animation;
using Engine.Graphics;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class AnimationPoseSamplingTest {
    [Fact]
    public void SamplingSparseChannelsUsesRestComponentsAndLeavesUnanimatedBonesUntouched() {
        using Model model = CreateModel();
        ModelAnimation clip = new() {
            Channels = [
                Translation("Root", 6f),
                Translation("Other", 9f)
            ]
        };
        AnimationPlayer player = new();
        player.SetAnimation(model, clip);
        Matrix?[] pose = new Matrix?[2];
        player.SampleAtTime(0f, pose);
        Assert.Equal(6f, pose[0]!.Value.Translation.X);
        Assert.Equal(9f, pose[1]!.Value.Translation.X);

        clip.Channels = [
            new ModelAnimation.AnimationChannel {
                TargetBoneName = "Root",
                Property = ModelAnimation.AnimationProperty.Scale,
                Sampler = new() { KeyTimes = [0f], Scales = [new Vector3(2f)] }
            },
            new ModelAnimation.AnimationChannel {
                TargetBoneName = "Other",
                Property = ModelAnimation.AnimationProperty.Weights,
                Sampler = new() { KeyTimes = [0f], Weights = [[1f]] }
            }
        ];
        pose[1] = Matrix.Identity;
        player.SampleAtTime(0f, pose);
        Assert.Equal(Matrix.CreateScale(2f) * model.m_bones[0].Transform, pose[0]);
        Assert.Equal(Matrix.Identity, pose[1]);
    }

    [Fact]
    public void AnAbsentCrossfadeTargetChannelDoesNotReuseThePreviousPose() {
        using Model model = CreateModel();
        ModelAnimation target = new() { Duration = 1f, Channels = [Translation("Other", 9f)] };
        AnimationTransition transition = new();
        Assert.True(transition.StartTransition(null, model, target, loop: true, duration: 1f));
        transition.Update(0.5f);

        Matrix?[] pose = new Matrix?[2];
        transition.SampleTransforms(pose, model);
        Assert.Equal(9f, pose[1]!.Value.Translation.X);

        target.Channels.Clear();
        Array.Clear(pose);
        transition.SampleTransforms(pose, model);
        Assert.Null(pose[1]);
    }

    static Model CreateModel() {
        Model model = new();
        model.m_bones.Add(new ModelBone {
            Model = model, Index = 0, Name = "Root", Transform = Matrix.CreateTranslation(new Vector3(2f, 0f, 0f))
        });
        model.m_bones.Add(new ModelBone {
            Model = model, Index = 1, Name = "Other", Transform = Matrix.Identity
        });
        return model;
    }

    static ModelAnimation.AnimationChannel Translation(string bone, float x) => new() {
        TargetBoneName = bone,
        Property = ModelAnimation.AnimationProperty.Translation,
        Sampler = new() { KeyTimes = [0f], Translations = [new Vector3(x, 0f, 0f)] }
    };
}
