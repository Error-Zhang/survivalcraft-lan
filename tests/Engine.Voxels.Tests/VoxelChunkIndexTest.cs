#nullable enable

using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests;

public sealed class VoxelChunkIndexTest {
    [Fact]
    public void ThreeDimensionalEntriesSurviveRemovalAndTombstoneReuse() {
        VoxelChunkIndex index = new(capacity: 8);
        List<Point3> coordinates = [];
        for (int value = -12; value <= 12; value++) {
            Point3 coordinate = new(value, value * 3, -value * 5);
            coordinates.Add(coordinate);
            Assert.True(index.TryAdd(coordinate, new VoxelChunk(coordinate)));
        }

        Assert.Equal(coordinates.Count, index.Count);
        for (int position = 0; position < coordinates.Count; position += 2) {
            Assert.True(index.TryRemove(coordinates[position], out VoxelChunk removed));
            Assert.Equal(coordinates[position], removed.Coordinates);
        }

        int remaining = coordinates.Count / 2;
        Assert.Equal(remaining, index.Count);
        for (int position = 0; position < coordinates.Count; position++) {
            bool expected = position % 2 != 0;
            Assert.Equal(expected, index.TryGet(coordinates[position], out _));
        }

        for (int position = 0; position < coordinates.Count; position += 2) {
            Assert.True(index.TryAdd(coordinates[position], null));
            Assert.True(index.TryGet(coordinates[position], out VoxelChunk? chunk));
            Assert.Null(chunk);
        }

        Assert.Equal(coordinates.Count, index.Count);
    }

    [Fact]
    public void NullValueIsAnOccupiedEntry() {
        VoxelChunkIndex index = new(capacity: 8);
        Point3 coordinates = new(7, -3, 11);

        Assert.True(index.TryAdd(coordinates, null));
        Assert.True(index.Contains(coordinates));
        Assert.True(index.TryGet(coordinates, out VoxelChunk? chunk));
        Assert.Null(chunk);
        Assert.True(index.TryRemove(coordinates, out chunk));
        Assert.Null(chunk);
        Assert.False(index.Contains(coordinates));
    }
}
