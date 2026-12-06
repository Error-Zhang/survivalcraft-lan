using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public class BoundingFrustumTest {
    [Fact]
    public void IdentityProjectionUsesZeroToOneDepthAndReusesCornerOrdering() {
        BoundingFrustum frustum = new(Matrix.Identity);

        Assert.True(frustum.Intersection(new Vector3(0, 0, 0.5f)));
        Assert.False(frustum.Intersection(new Vector3(0, 0, -0.1f)));
        Assert.False(frustum.Intersection(new Vector3(0, 0, 1.1f)));
        Assert.False(frustum.Intersection(new BoundingBox(new Vector3(1.1f, 0, 0), new Vector3(2, 1, 1))));
        Assert.True(frustum.Intersection(new BoundingSphere(new Vector3(1.1f, 0, 0.5f), 0.2f)));
        Assert.Equal(new Vector3(-1, 1, 0), frustum.Corners[0]);
        Assert.Equal(new Vector3(1, -1, 1), frustum.Corners[6]);
    }
}
