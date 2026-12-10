using Engine.Animation;
using Engine.Graphics;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class AnimationSourcePoolTest {
    [Fact]
    public void RentClipReusesReturnedSource() {
        AnimationSourcePool.Clear();
        using Model model = new();
        ModelAnimation animation = new() { Duration = 1f, Name = "test" };

        ClipAnimationSource first = AnimationSourcePool.RentClip(model, animation);
        first.OnAnimationEvent += static (_, _) => { };
        AnimationSourcePool.Return(first);

        Assert.Null(first.m_model);
        Assert.Null(first.m_animation);
        Assert.Null(first.m_config);
        Assert.False(first.IsPlaying);

        ClipAnimationSource second = AnimationSourcePool.RentClip(model, animation);

        Assert.Same(first, second);
        Assert.Same(model, second.m_model);
        Assert.Same(animation, second.m_animation);

        AnimationSourcePool.Return(second);
        AnimationSourcePool.Clear();
    }

    [Fact]
    public void ReducingPoolSizeTrimsExistingSources() {
        AnimationSourcePool.Clear();
        AnimationSourcePool.SetMaxPoolSize(2);
        using Model model = new();
        ModelAnimation animation = new() { Duration = 1f, Name = "capacity" };

        ClipAnimationSource first = AnimationSourcePool.RentClip(model, animation);
        ClipAnimationSource second = AnimationSourcePool.RentClip(model, animation);
        AnimationSourcePool.Return(first);
        AnimationSourcePool.Return(second);
        AnimationSourcePool.SetMaxPoolSize(1);

        Assert.Equal(1, AnimationSourcePool.Count);

        AnimationSourcePool.SetMaxPoolSize(64);
        AnimationSourcePool.Clear();
    }
}
