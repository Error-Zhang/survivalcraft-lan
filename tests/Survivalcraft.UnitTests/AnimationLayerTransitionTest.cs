using Engine;
using Engine.Animation;
using Engine.Graphics;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class AnimationLayerTransitionTest {
    [Fact]
    public void AdditiveFadeOutStopsAndRemovesTheLayerFromTheBlendedPose() {
        using Model model = new();
        model.m_bones.Add(new ModelBone { Model = model, Index = 0, Name = "Root", Transform = Matrix.Identity });
        ModelAnimation clip = new() {
            Duration = 1f,
            Channels = [
                new ModelAnimation.AnimationChannel {
                    TargetBoneName = "Root",
                    Property = ModelAnimation.AnimationProperty.Translation,
                    Sampler = new ModelAnimation.AnimationSampler {
                        KeyTimes = [0f, 1f],
                        Translations = [new Vector3(2f, 0f, 0f), new Vector3(2f, 0f, 0f)],
                        Interpolation = ModelAnimation.InterpolationType.Linear
                    }
                }
            ]
        };

        AnimationLayer layer = new("Additive", 1, AnimationBlendMode.Additive);
        AnimationBlender blender = new();
        Matrix?[] pose = new Matrix?[1];
        layer.PlayAnimation(model, clip);
        layer.Player.PreservePose = true;
        layer.SetHoldPose(true);
        layer.DeactivateAndClear(0.25f);

        layer.Update(0.125f, null);
        blender.BlendLayers([layer], pose, model);
        Assert.True(layer.IsActive);
        Assert.Equal(1f, pose[0]!.Value.Translation.X);

        layer.Update(0.125f, null);
        blender.BlendLayers([layer], pose, model);
        Assert.False(layer.IsActive);
        Assert.False(layer.Player.IsPlaying);
        Assert.Null(layer.Transition);
        Assert.Null(pose[0]);
        Assert.Same(clip, layer.Player.Animation);

        layer.PlayAnimation(model, clip);
        Assert.True(layer.IsActive);
    }

    [Fact]
    public void CrossfadePromotesTheTargetAndForwardsItsEventsOnce() {
        AnimationLayer layer = new("Additive", 1, AnimationBlendMode.Additive);
        layer.PlayAnimation(null, new ModelAnimation { Duration = 1f });
        Assert.True(layer.CrossFade(null, new ModelAnimation { Duration = 1f }, 0.5f));
        AnimationPlayer target = layer.AnimationPlayer;
        target.AddEvent("during", 0.25f);
        target.AddEvent("after", 0.75f);
        List<string> events = [];
        layer.OnAnimationEvent += animationEvent => events.Add(animationEvent.Name);

        layer.Update(0.25f, null);
        layer.Update(0.25f, null);
        Assert.Null(layer.Transition);
        Assert.Same(target, layer.Player);
        layer.Update(0.25f, null);
        Assert.Equal(["during", "after"], events);
    }
}
