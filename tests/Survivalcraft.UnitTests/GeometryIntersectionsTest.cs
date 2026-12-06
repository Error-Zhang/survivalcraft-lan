using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class GeometryIntersectionsTest {
    [Fact]
    public void BoxSeparationKeepsTouchingFacesAndTieDirection() {
        BoundingBox box = new(0, 0, 0, 2, 2, 2);

        Assert.Equal(0f, box.GetSeparationOnAxis(new BoundingBox(1, 2, 0, 3, 3, 2), 0));
        Assert.Equal(-1f, box.GetSeparationOnAxis(new BoundingBox(1, 0, 0, 3, 2, 2), 0));
        Assert.Equal(1f, box.GetSeparationOnAxis(new BoundingBox(0, -1, 0, 2, 1, 2), 1));
        Assert.Equal(2f, box.GetSeparationOnAxis(box, 2));
    }

    [Fact]
    public void BoxSeparationRetainsRepresentableOverlapFarFromOrigin() {
        BoundingBox box = new(1_048_576f, 0, 0, 1_048_576.625f, 1, 1);
        BoundingBox obstacle = new(1_048_576.5f, 0, 0, 1_048_576.875f, 1, 1);

        float move = box.GetSeparationOnAxis(obstacle, 0);

        Assert.Equal(-0.125f, move);
        Assert.Equal(obstacle.Min.X, box.Max.X + move);
    }

    [Fact]
    public void BoxSweepIncludesBothEndpointsForMixedDisplacement() {
        BoundingBox box = new(1, 2, 3, 4, 5, 6);

        Assert.Equal(new BoundingBox(-2, 2, 3, 4, 10, 6), box.Sweep(new Vector3(-3, 5, 0)));
    }

    [Fact]
    public void TransformedBoxMatchesEveryCornerUnderReflectionAndShear() {
        BoundingBox box = new(-4, 3, -2, 5, 7, 9);
        Matrix transform = new(
            -2f, 1.2f, -0.5f, 0f,
            0.4f, 0.2f, -0.7f, 0f,
            -1f, 3f, 0.3f, 0f,
            25f, 60f, -15f, 1f);
        BoundingBox expected = new(box.Corners.Select(corner => Vector3.Transform(corner, transform)));

        Assert.Equal(expected, BoundingBox.Transform(box, transform));
    }

    [Fact]
    public void RayRectangleRequiresTheAxisIntervalsToOverlap() {
        BoundingRectangle rectangle = new(0, 0, 1, 1);
        Ray2 miss = new(new Vector2(0, -2), new Vector2(1, 1));
        Ray2 corner = new(new Vector2(-2, -2), new Vector2(1, 1));

        Assert.Null(miss.Intersection(rectangle));
        Assert.Equal(2f, corner.Intersection(rectangle));
    }

    [Fact]
    public void RayBoxCanEnterTwoAxesAtTheSameParameter() {
        BoundingBox box = new(-3, -3, -3, -1, -1, -1);
        Ray3 ray = new(new Vector3(-5, -5, -2), new Vector3(2, 2, 0));

        Assert.Equal(1f, ray.Intersection(box));
        Assert.Equal(new Vector3(-3, -3, -2), ray.Sample(ray.Intersection(box).Value));
        Assert.Null(new Ray3(new Vector3(-5, -5, -4), ray.Direction).Intersection(box));
        Assert.Equal(1f, new Ray3(new Vector3(1, -2, -2), new Vector3(-2, 0, 0)).Intersection(box));
    }

    [Fact]
    public void RaysSupportBoundaryPointsAndRejectInvalidCoordinates() {
        BoundingRectangle point = new(1, -2, 1, -2);
        Assert.Equal(0f, new Ray2(new Vector2(1, -2), Vector2.Zero).Intersection(point));
        Assert.Null(new Ray2(new Vector2(1, -3), Vector2.Zero).Intersection(point));
        Assert.Null(new Ray2(Vector2.Zero, new Vector2(float.NaN, -1)).Intersection(point));
        Assert.Null(new Ray2(Vector2.Zero, Vector2.UnitX).Intersection(new BoundingRectangle(2, -1, 1, 1)));

        BoundingBox flatBox = new(1, -1, -1, 1, 1, 1);
        Assert.Equal(1f, new Ray3(Vector3.Zero, Vector3.UnitX).Intersection(flatBox));
        Assert.Null(new Ray3(new Vector3(float.NaN, 0, 0), Vector3.UnitX).Intersection(flatBox));

        Ray3 wideRay = new(new Vector3(-float.MaxValue, 0, 0), new Vector3(float.MaxValue, 0, 0));
        BoundingBox farFace = new(float.MaxValue, -1, -1, float.MaxValue, 1, 1);
        Assert.Equal(2f, wideRay.Intersection(farFace));
    }

    [Fact]
    public void RoundHitsUseRayParametersForNonUnitDirections() {
        BoundingCircle circle = new(new Vector2(-3, 0), 1);
        BoundingSphere sphere = new(new Vector3(-3, 0, 0), 1);
        Ray2 ray2 = new(new Vector2(-10, 0), new Vector2(2, 0));
        Ray3 ray3 = new(new Vector3(-10, 0, 0), new Vector3(2, 0, 0));

        Assert.Equal(3f, ray2.Intersection(circle));
        Assert.Equal(3f, ray3.Intersection(sphere));
        Assert.Equal(0f, new Ray3(new Vector3(-4, 0, 0), -Vector3.UnitX).Intersection(sphere));
        Assert.Null(new Ray2(ray2.Position, Vector2.Zero).Intersection(circle));
        Assert.Null(ray3.Intersection(new BoundingSphere(sphere.Center, float.NaN)));
        Assert.Null(ray2.Intersection(new BoundingCircle(circle.Center, -1)));
    }

    [Fact]
    public void RoundIntersectionDistinguishesDistantTangentsFromMisses() {
        Ray3 ray = new(Vector3.Zero, Vector3.UnitX);
        float far = 1e10f;
        Assert.Equal(far, ray.Intersection(new BoundingSphere(new Vector3(far, 1, 0), 1)));
        Assert.Null(ray.Intersection(new BoundingSphere(new Vector3(far, 1.001f, 0), 1)));
    }

    [Fact]
    public void SphereBoxUsesDistanceToTheClosedBounds() {
        BoundingBox narrow = new(-0.4f, -0.4f, -0.4f, 0.4f, 0.4f, 0.4f);
        BoundingSphere containedCenter = new(Vector3.Zero, 0.5f);
        Assert.True(narrow.Intersection(containedCenter));

        BoundingBox box = new(0, 0, 0, 1, 1, 1);
        Assert.True(box.Intersection(new BoundingSphere(new Vector3(2, 0.5f, 0.5f), 1)));
        Assert.False(box.Intersection(new BoundingSphere(new Vector3(2, 2, 0.5f), 1)));
        Assert.False(box.Intersection(new BoundingSphere(new Vector3(float.NaN, 0, 0), 1)));
        Assert.False(new BoundingRectangle(1, 0, -1, 1).Intersection(new BoundingCircle(Vector2.Zero, 1)));
        Assert.False(new BoundingCircle(Vector2.Zero, -1).Contains(Vector2.Zero));
    }

    [Fact]
    public void IntegerOverlapUsesHalfOpenIntervalsWithWideIntermediateCoordinates() {
        Box a = new(0, 0, -5, 2, 2, 4);
        Box b = new(0, 0, -2, 2, 2, 4);
        Assert.Equal(new Box(0, 0, -2, 2, 2, 1), Box.Intersection(a, b));
        Assert.Equal(Box.Empty, Box.Intersection(a, new Box(0, 0, -1, 2, 2, 3)));
        Assert.True(new Box(0, 0, int.MaxValue - 1, 3, 3, 4).Contains(new Point3(1, 1, int.MaxValue)));

        Rectangle c = new(int.MaxValue - 1, -2, 6, 2);
        Rectangle d = new(int.MaxValue - 3, -3, 6, 2);
        Assert.True(c.Contains(new Point2(int.MaxValue, -1)));
        Assert.True(c.Intersection(d));
        Assert.Equal(new Rectangle(int.MaxValue - 1, -2, 4, 1), Rectangle.Intersection(c, d));
    }

    [Fact]
    public void LinesRejectParallelOrInvalidSolutionsAndPlanesKeepSignedParameters() {
        Line2 horizontal = new(0, 1, -4);
        Assert.Equal(new Vector2(-2, 4), Line2.Intersection(new Line2(1, 0, 2), horizontal));
        Assert.Null(Line2.Intersection(horizontal, new Line2(0, 2, 6)));
        Assert.Null(Line2.Intersection(horizontal, new Line2(float.NaN, 0, 2)));

        Ray3 ray = new(Vector3.Zero, Vector3.UnitX);
        Assert.Equal(-2f, ray.Intersection(new Plane(Vector3.UnitX, 2)));
        Assert.Null(ray.Intersection(new Plane(Vector3.UnitY, 1)));
        Assert.Null(ray.Intersection(new Plane(Vector3.UnitX, float.NaN)));
    }

    [Fact]
    public void SegmentNearestPointKeepsTheProjectionOfADistantPoint() {
        Segment2 segment2 = new(Vector2.Zero, new Vector2(2, 0));
        Assert.Equal(new Vector2(1, 0), Segment2.NearestPoint(segment2, new Vector2(1, 1e8f)));
        Assert.Equal(segment2.Start, Segment2.NearestPoint(segment2, new Vector2(-1, 1e8f)));
        Assert.Equal(segment2.End, Segment2.NearestPoint(segment2, new Vector2(3, 1e8f)));
        Segment2 wide = new(new Vector2(1e30f, 0), new Vector2(1, 0));
        Assert.Equal(wide.End, Segment2.NearestPoint(wide, Vector2.Zero));

        Segment3 segment3 = new(Vector3.Zero, new Vector3(2, 0, 0));
        Assert.Equal(new Vector3(1, 0, 0), Segment3.NearestPoint(segment3, new Vector3(1, 1e8f, 0)));
        Vector3 start = new(3, -4, 5);
        Assert.Equal(start, Segment3.NearestPoint(new Segment3(start, start), Vector3.Zero));
    }
}
