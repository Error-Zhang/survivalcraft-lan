using System.Runtime.CompilerServices;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class WaterSurfaceOverlayTest {
    [Fact]
    public void SplitScreenViewsUseTheirOwnDepthAndTransition() {
        SubsystemSky sky = new() { ViewUnderWaterDepth = 0f };
        Camera firstView = CreateView();
        Camera secondView = CreateView();
        ComponentScreenOverlays firstOverlay = new() { m_subsystemSky = sky };
        ComponentScreenOverlays secondOverlay = new() { m_subsystemSky = sky };

        sky.SetViewWaterDepth(firstView, 1.25f);
        sky.SetViewWaterDepth(secondView, 0f);
        Assert.True(firstOverlay.ObserveWaterSurface(firstView, 12d));
        Assert.True(secondOverlay.ObserveWaterSurface(secondView, 12d));
        Assert.True(firstOverlay.m_isUnderWater);
        Assert.Equal(12d, firstOverlay.m_waterSurfaceCrossTime);
        Assert.False(secondOverlay.m_isUnderWater);
        Assert.Null(secondOverlay.m_waterSurfaceCrossTime);

        sky.SetViewWaterDepth(firstView, 0f);
        sky.SetViewWaterDepth(secondView, 2f);
        Assert.True(secondOverlay.ObserveWaterSurface(secondView, 17d));
        Assert.True(firstOverlay.ObserveWaterSurface(firstView, 17d));
        Assert.False(firstOverlay.m_isUnderWater);
        Assert.Equal(17d, firstOverlay.m_waterSurfaceCrossTime);
        Assert.True(secondOverlay.m_isUnderWater);
        Assert.Equal(17d, secondOverlay.m_waterSurfaceCrossTime);
    }

    [Fact]
    public void UnknownDepthPreservesWaterStateAndCrossingTimeUntilDryDepthIsKnown() {
        SubsystemSky sky = new();
        Camera camera = CreateView();
        ComponentScreenOverlays overlay = new() { m_subsystemSky = sky };
        Assert.False(overlay.ObserveWaterSurface(camera, 9d));
        Assert.Null(overlay.m_waterSurfaceCrossTime);

        sky.SetViewWaterDepth(camera, 0.5f);
        Assert.True(overlay.ObserveWaterSurface(camera, 10d));
        Assert.True(overlay.m_isUnderWater);
        Assert.Equal(10d, overlay.m_waterSurfaceCrossTime);

        sky.SetViewWaterDepth(camera, null);
        Assert.False(overlay.ObserveWaterSurface(camera, 15d));
        Assert.True(overlay.m_isUnderWater);
        Assert.Equal(10d, overlay.m_waterSurfaceCrossTime);

        sky.SetViewWaterDepth(camera, 0f);
        Assert.True(overlay.ObserveWaterSurface(camera, 17d));
        Assert.False(overlay.m_isUnderWater);
        Assert.Equal(17d, overlay.m_waterSurfaceCrossTime);
    }

    [Fact]
    public void RightEyeDoesNotReplaceLeftEyeTransitionOnTheSameVrCamera() {
        SubsystemSky sky = new();
        Camera camera = CreateView();
        ComponentScreenOverlays overlay = new() { m_subsystemSky = sky };

        camera.Eye = VrEye.Left;
        sky.SetViewWaterDepth(camera, 0.25f);
        Assert.True(overlay.ObserveWaterSurface(camera, 12d));
        Assert.True(overlay.m_isUnderWater);
        Assert.Equal(12d, overlay.m_waterSurfaceCrossTime);

        camera.Eye = VrEye.Right;
        sky.SetViewWaterDepth(camera, 0f);
        Assert.True(overlay.ObserveWaterSurface(camera, 13d));
        Assert.True(overlay.m_isUnderWater);
        Assert.Equal(12d, overlay.m_waterSurfaceCrossTime);

        camera.Eye = VrEye.Left;
        sky.SetViewWaterDepth(camera, 0f);
        Assert.True(overlay.ObserveWaterSurface(camera, 14d));
        Assert.False(overlay.m_isUnderWater);
        Assert.Equal(14d, overlay.m_waterSurfaceCrossTime);
    }

    static Camera CreateView() => new FixedCamera((GameWidget)RuntimeHelpers.GetUninitializedObject(typeof(GameWidget)));
}
