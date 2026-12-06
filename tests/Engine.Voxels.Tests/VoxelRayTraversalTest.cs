using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests;

public class VoxelRayTraversalTest {
    [Fact]
    public void TraversesNegativeCoordinatesWithDistancesInWorldUnits() {
        VoxelRayTraversal traversal = new(new Vector3(-1.25f, 1.5f, -2f), new Vector3(1.25f, 1.5f, -2f));
        Assert.Equal(Vector3.UnitX, traversal.Ray.Direction);
        AssertCell(ref traversal, new Point3(-2, 1, -2), 0f, 0.25f);
        AssertCell(ref traversal, new Point3(-1, 1, -2), 0.25f, 1.25f);
        AssertCell(ref traversal, new Point3(0, 1, -2), 1.25f, 2.25f);
        AssertCell(ref traversal, new Point3(1, 1, -2), 2.25f, 2.5f);
        Assert.False(traversal.MoveNext());
        Assert.False(traversal.MoveNext());
    }

    [Fact]
    public void VisitsCornerTieInAxisOrder() {
        VoxelRayTraversal traversal = new(new Vector3(0.5f), new Vector3(1.5f));
        float cornerDistance = traversal.Length * 0.5f;
        AssertCell(ref traversal, Point3.Zero, 0f, cornerDistance);
        AssertCell(ref traversal, new Point3(1, 0, 0), cornerDistance, cornerDistance);
        AssertCell(ref traversal, new Point3(1, 1, 0), cornerDistance, cornerDistance);
        AssertCell(ref traversal, new Point3(1, 1, 1), cornerDistance, traversal.Length);
        Assert.False(traversal.MoveNext());
    }

    [Fact]
    public void VisitsEndpointWhenAnotherAxisEndsOnThatBoundary() {
        VoxelRayTraversal traversal = new(new Vector3(1.5f, 0.5f, 0.5f), new Vector3(1f, 1f, 0.5f));
        AssertCell(ref traversal, new Point3(1, 0, 0), 0f, traversal.Length);
        AssertCell(ref traversal, new Point3(1, 1, 0), traversal.Length, traversal.Length);
        Assert.False(traversal.MoveNext());
    }

    [Fact]
    public void ClipsToMaximumDistanceAndHandlesPointAndInvalidSegments() {
        Vector3 start = new(0.5f);
        VoxelRayTraversal traversal = new(start, new Vector3(2.5f, 0.5f, 0.5f), maximumDistance: 1f);
        AssertCell(ref traversal, Point3.Zero, 0f, 0.5f);
        AssertCell(ref traversal, new Point3(1, 0, 0), 0.5f, 1f);
        Assert.False(traversal.MoveNext());

        traversal = new(start, start);
        AssertCell(ref traversal, Point3.Zero, 0f, 0f);
        Assert.False(traversal.MoveNext());

        traversal = new(start, new Vector3(float.NaN));
        Assert.False(traversal.MoveNext());
    }

    [Fact]
    public void ClippingPreservesAnEndpointBetweenRepresentableFloatCoordinates() {
        VoxelRayTraversal traversal = new(new Vector3(16_777_214f, 0f, 0f), new Vector3(16_777_218f, 0f, 0f),
            maximumDistance: 3f);

        AssertCell(ref traversal, new Point3(16_777_214, 0, 0), 0f, 1f);
        AssertCell(ref traversal, new Point3(16_777_215, 0, 0), 1f, 2f);
        AssertCell(ref traversal, new Point3(16_777_216, 0, 0), 2f, 3f);
        AssertCell(ref traversal, new Point3(16_777_217, 0, 0), 3f, 3f);
        Assert.False(traversal.MoveNext());
    }

    static void AssertCell(ref VoxelRayTraversal traversal, Point3 cell, float entryDistance, float exitDistance) {
        Assert.True(traversal.MoveNext());
        Assert.Equal(cell, traversal.Cell);
        Assert.Equal(entryDistance, traversal.EntryDistance, 5);
        Assert.Equal(exitDistance, traversal.ExitDistance, 5);
    }
}
