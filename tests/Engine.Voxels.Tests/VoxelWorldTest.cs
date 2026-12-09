using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests {
    public class VoxelWorldTest {
        [Fact]
        public void ChunksAtTheSameHorizontalPositionHaveIndependentCells() {
            VoxelWorld world = new(new VoxelWorldHeight(0, 255));
            Point3 lowerCell = new(-1, 15, -17);
            Point3 upperCell = new(-1, 16, -17);
            Point3 lowerChunk = VoxelChunk.GetChunkCoordinates(lowerCell);
            Point3 upperChunk = VoxelChunk.GetChunkCoordinates(upperCell);
            VoxelChunk lower = new(lowerChunk);
            VoxelChunk upper = new(upperChunk);
            VoxelValue value = new(4095, 15, VoxelValue.MaximumData);

            Assert.True(world.TryAddChunk(lower));
            Assert.True(world.TryAddChunk(upper));
            Assert.False(world.TryAddChunk(new VoxelChunk(upperChunk)));
            Assert.True(world.TrySetCell(upperCell, value));

            Assert.True(world.TryGetCell(lowerCell, out VoxelValue lowerValue));
            Assert.Equal(default, lowerValue);
            Assert.True(world.TryGetCell(upperCell, out VoxelValue upperValue));
            Assert.Equal(value, upperValue);
            Assert.True(world.TryRemoveChunk(lowerChunk, out VoxelChunk removed));
            Assert.Same(lower, removed);
            Assert.False(world.TryGetCell(lowerCell, out _));
            Assert.False(world.TrySetCell(lowerCell, value));
            Assert.True(world.TryGetChunk(upperChunk, out VoxelChunk retained));
            Assert.Same(upper, retained);
        }

        [Fact]
        public void ChunkAddressesMustMapToRepresentableHorizontalCells() {
            VoxelWorld world = new(new VoxelWorldHeight(0, 0));
            Point3 crossing = new(int.MinValue, 0, int.MaxValue);
            Point3 valid = VoxelChunk.GetChunkCoordinates(crossing);

            Assert.True(world.TryAddChunk(new VoxelChunk(valid)));
            Assert.True(world.TrySetCell(crossing, new VoxelValue(4095)));
            Assert.True(world.TryGetCell(crossing, out VoxelValue value));
            Assert.Equal(4095, value.BlockId);
            Assert.False(world.TryAddChunk(new VoxelChunk(new Point3(valid.X - 1, 0, valid.Z))));
            Assert.False(world.TryAddChunk(new VoxelChunk(new Point3(valid.X, 0, valid.Z + 1))));
        }

        [Fact]
        public void CellAccessRespectsHeightEvenInPartiallyInBoundsChunks() {
            VoxelWorld world = new(new VoxelWorldHeight(-17, -1));
            Assert.True(world.TryAddChunk(new VoxelChunk(new Point3(0, -2, 0))));
            Assert.True(world.TryAddChunk(new VoxelChunk(new Point3(0, -1, 0))));
            Assert.False(world.TryAddChunk(new VoxelChunk(Point3.Zero)));

            Assert.True(world.TrySetCell(new Point3(0, -17, 0), new VoxelValue(1024)));
            Assert.True(world.TryGetCell(new Point3(0, -17, 0), out VoxelValue value));
            Assert.Equal(1024, value.BlockId);
            Assert.True(world.TryGetCell(new Point3(0, -1, 0), out _));
            Assert.False(world.TrySetCell(new Point3(0, -18, 0), new VoxelValue(1)));
            Assert.False(world.TryGetCell(new Point3(0, -18, 0), out _));
            Assert.False(world.TryGetCell(Point3.Zero, out _));
        }

        [Fact]
        public void ChunkBoundsClipToPlayableCellsBeforeRounding() {
            VoxelWorldHeight height = new(-17, 5);
            Assert.True(height.TryGetChunkBounds(new Point3(-17, -20, -1), new Point3(16, 14, 16),
                out Point3 minChunk, out Point3 maxChunk));
            Assert.Equal(new Point3(-2, -2, -1), minChunk);
            Assert.Equal(new Point3(1, 0, 1), maxChunk);
            Assert.False(height.TryGetChunkBounds(new Point3(0, -18, 0), new Point3(0, -18, 0), out _, out _));
            Assert.False(height.TryGetChunkBounds(new Point3(0, 6, 0), new Point3(0, 6, 0), out _, out _));
        }

        [Theory]
        [InlineData(-1, 0, 0)]
        [InlineData(0, -1, 0)]
        [InlineData(0, 0, -1)]
        public void ChunkBoundsRejectInvertedRanges(int x, int y, int z) {
            VoxelWorldHeight height = new(-17, 5);
            Point3 maxCell = new(x, y, z);
            Assert.Throws<ArgumentOutOfRangeException>("maxCell",
                () => height.TryGetChunkBounds(Point3.Zero, maxCell, out _, out _));
        }

        [Fact]
        public void ChunkBoundsCoverTheFullIntegerCellRange() {
            VoxelWorldHeight height = new(int.MinValue, int.MaxValue);
            Point3 minCell = new(int.MinValue, int.MinValue, int.MinValue);
            Point3 maxCell = new(int.MaxValue, int.MaxValue, int.MaxValue);
            Assert.True(height.TryGetChunkBounds(minCell, maxCell, out Point3 minChunk, out Point3 maxChunk));
            Assert.Equal(new Point3(VoxelChunk.MinimumChunkCoordinate, VoxelChunk.MinimumChunkCoordinate,
                VoxelChunk.MinimumChunkCoordinate), minChunk);
            Assert.Equal(new Point3(VoxelChunk.MaximumChunkCoordinate, VoxelChunk.MaximumChunkCoordinate,
                VoxelChunk.MaximumChunkCoordinate), maxChunk);

            VoxelWorld world = new(height);
            Assert.True(world.TryAddChunk(new VoxelChunk(maxChunk)));
            Assert.True(world.AreChunksLoaded(maxCell, maxCell));
            Assert.False(world.AreChunksLoaded(minCell, maxCell));
        }

        [Fact]
        public void ChunkCoverageRequiresAllInteriorChunksAndCountsLoadedAir() {
            VoxelWorld world = new(new VoxelWorldHeight(-17, 5));
            Point3 minCell = new(-1, -20, 0);
            Point3 maxCell = new(0, 6, 0);
            Point3 missingChunk = new(0, -1, 0);
            for (int x = -1; x <= 0; x++) {
                for (int y = -2; y <= 0; y++) {
                    Point3 coordinates = new(x, y, 0);
                    if (coordinates != missingChunk) {
                        Assert.True(world.TryAddChunk(new VoxelChunk(coordinates)));
                    }
                }
            }

            Assert.False(world.AreChunksLoaded(minCell, maxCell));
            Assert.True(world.AreChunksLoaded(new Point3(16, 6, 0), new Point3(16, 6, 0)));
            Assert.True(world.TryAddChunk(new VoxelChunk(missingChunk)));
            Assert.True(world.AreChunksLoaded(minCell, maxCell));
            Assert.True(world.TryRemoveChunk(missingChunk, out _));
            Assert.False(world.AreChunksLoaded(minCell, maxCell));
        }

        [Fact]
        public void StreamingMovesVerticallyWithoutReloadingTheSharedChunk() {
            VoxelWorld world = new(new VoxelWorldHeight(-17, 255));
            List<Point3> loaded = [];
            List<Point3> released = [];
            bool Load(Point3 coordinates, out VoxelChunk chunk) {
                loaded.Add(coordinates);
                chunk = new VoxelChunk(coordinates);
                return true;
            }

            world.UpdateStreaming([new(new Vector3(-1, -2, 0), 0, 16)], Load, (coordinates, _) => released.Add(coordinates));
            Assert.Equal([new Point3(-1, -2, 0), new Point3(-1, -1, 0), new Point3(-1, 0, 0)], loaded);

            loaded.Clear();
            world.UpdateStreaming([new(new Vector3(-1, 16, 0), 0, 16)], Load, (coordinates, _) => released.Add(coordinates));
            Assert.Equal([new Point3(-1, 1, 0), new Point3(-1, 2, 0)], loaded);
            Assert.Equal(2, released.Count);
            Assert.Contains(new Point3(-1, -2, 0), released);
            Assert.Contains(new Point3(-1, -1, 0), released);
            Assert.DoesNotContain(new Point3(-1, 0, 0), released);
            Assert.True(world.TryGetChunk(new Point3(-1, 0, 0), out _));
        }

        [Fact]
        public void StreamingRetainsChunkWhenItsReleaseFails() {
            VoxelWorld world = new(new VoxelWorldHeight(0, 255));
            VoxelChunk chunk = new(Point3.Zero);
            Assert.True(world.TryAddChunk(chunk));

            Assert.Throws<IOException>(() => world.UpdateStreaming([], LoadAir,
                static (_, _) => throw new IOException("Cannot save chunk.")));
            Assert.True(world.TryGetChunk(Point3.Zero, out VoxelChunk retained));
            Assert.Same(chunk, retained);
        }

        [Theory]
        [InlineData(4095, 0, 0)]
        [InlineData(0, 15, 0)]
        [InlineData(0, 0, 7)]
        public void StreamingDistinguishesPendingChunksFromGeneratedAir(int blockId, int light, int data) {
            VoxelWorld world = new(new VoxelWorldHeight(-16, 0));
            VoxelStreamingWindow window = new(new Vector3(0, -1, 0), 0, 2);
            Point3 upper = Point3.Zero;
            Point3 lower = new(0, -1, 0);
            world.UpdateStreaming([window], LoadReady, static (_, _) => { });
            Assert.False(world.TryGetCell(upper, out _));
            Assert.True(world.TryGetCell(lower, out VoxelValue air));
            Assert.Equal(default, air);

            world.UpdateStreaming([window], LoadAir, static (_, _) => { });
            Assert.True(world.TryGetChunk(upper, out VoxelChunk chunk));
            Assert.Null(chunk);
            Assert.True(world.AreChunksLoaded(new Point3(0, -16, 0), upper));
            Assert.True(world.TrySetCell(upper, default));
            Assert.True(world.TryGetChunk(upper, out chunk));
            Assert.Null(chunk);

            VoxelValue written = new(blockId, light, data);
            Assert.True(world.TrySetCell(upper, written));
            Assert.True(world.TryGetChunk(upper, out chunk));
            Assert.NotNull(chunk);
            Assert.Equal(upper, chunk.Coordinates);
            Assert.True(world.TryGetCell(upper, out VoxelValue actual));
            Assert.Equal(written, actual);
            Assert.True(world.TryRemoveChunk(lower, out chunk));
            Assert.Null(chunk);
            Assert.False(world.TryGetChunk(lower, out _));

            static bool LoadReady(Point3 coordinates, out VoxelChunk chunk) =>
                LoadAir(coordinates, out chunk) && coordinates.Y < 0;
        }

        [Fact]
        public void StreamingPublishesKnownAirBeforeReleaseAndRetainsItOnFailure() {
            VoxelWorld world = new(new VoxelWorldHeight(0, 255));
            VoxelStreamingWindow window = new(Vector3.Zero, 0, 0);
            world.UpdateStreaming([window], LoadAir, static (_, _) => { });

            Assert.Throws<IOException>(() => world.UpdateStreaming([], LoadAir, (coordinates, chunk) => {
                Assert.Equal(Point3.Zero, coordinates);
                Assert.Null(chunk);
                Assert.True(world.TryGetChunk(coordinates, out VoxelChunk resident));
                Assert.Null(resident);
                Assert.True(world.TryGetCell(Point3.Zero, out VoxelValue value));
                Assert.Equal(default, value);
                Assert.Throws<InvalidOperationException>(() => world.TrySetCell(Point3.Zero, new VoxelValue(1)));
                Assert.Throws<InvalidOperationException>(() => world.TryRemoveChunk(coordinates, out _));
                throw new IOException("Cannot save air.");
            }));
            Assert.True(world.TryGetChunk(Point3.Zero, out VoxelChunk retained));
            Assert.Null(retained);

            List<Point3> released = [];
            world.UpdateStreaming([], LoadAir, (coordinates, chunk) => {
                Assert.Null(chunk);
                released.Add(coordinates);
            });
            Assert.Equal([Point3.Zero], released);
            Assert.False(world.TryGetChunk(Point3.Zero, out _));
        }

        [Fact]
        public void OverlappingWindowsRequestEachPendingChunkOnlyOncePerUpdate() {
            VoxelWorld world = new(new VoxelWorldHeight(0, 255));
            VoxelStreamingWindow window = new(Vector3.Zero, 0, 0);
            int requests = 0;
            world.UpdateStreaming([window, window], LoadPending, static (_, _) => { });
            Assert.Equal(1, requests);

            world.UpdateStreaming([window, window], LoadPending, static (_, _) => { });
            Assert.Equal(2, requests);

            bool LoadPending(Point3 coordinates, out VoxelChunk chunk) {
                requests++;
                chunk = null;
                return false;
            }
        }

        [Fact]
        public void StreamingRejectsReentrantWorldMutationsAndCanRetry() {
            VoxelWorld world = new(new VoxelWorldHeight(0, 255));
            VoxelStreamingWindow window = new(Vector3.Zero, 0, 0);
            Assert.Throws<InvalidOperationException>(() => world.UpdateStreaming([window], LoadReentrantly, static (_, _) => { }));
            Assert.False(world.TryGetChunk(Point3.Zero, out _));

            world.UpdateStreaming([window], LoadAir, static (_, _) => { });
            Assert.True(world.TryGetChunk(Point3.Zero, out _));

            bool LoadReentrantly(Point3 coordinates, out VoxelChunk chunk) {
                chunk = new VoxelChunk(coordinates);
                return world.TryAddChunk(chunk);
            }
        }

        static bool LoadAir(Point3 _, out VoxelChunk chunk) {
            AirSource source = default;
            chunk = VoxelDensityGenerator.GenerateSection(_, ref source);
            return true;
        }

        readonly struct AirSource : IVoxelSectionSource {
            public VoxelValue SampleCell(Point3 _) => default;
        }

        [Fact]
        public void WindowClampsHeightAndCanExcludeTheContainingColumn() {
            VoxelWorldHeight height = new(-17, 5);
            VoxelStreamingWindow window = new(new Vector3(-1, -16, -1), 0f, 64f);
            List<Point3> included = [];
            foreach (Point3 coordinates in window.EnumerateChunks(height)) {
                included.Add(coordinates);
            }
            Assert.Equal([new Point3(-1, -2, -1), new Point3(-1, -1, -1), new Point3(-1, 0, -1)], included);
            Assert.False(window.EnumerateChunks(height, includeContainingColumn: false).MoveNext());
            Assert.False(new VoxelStreamingWindow(new Vector3(0, 128, 0), 32f, 16f).EnumerateChunks(height).MoveNext());
        }

        [Fact]
        public void SmallStreamingWindowsCanCrossChunkBoundariesFarFromTheOrigin() {
            const int farCell = 1 << 30;
            const int centerChunk = farCell / VoxelChunk.Size;
            VoxelStreamingWindow window = new(new Vector3(farCell, farCell, 8), 20, 20);
            VoxelWorldHeight height = new(int.MinValue, int.MaxValue);

            List<Point3> included = [];
            foreach (Point3 chunk in window.EnumerateChunks(height)) {
                Assert.True(window.Contains(chunk));
                included.Add(chunk);
            }

            Assert.Equal(24, included.Count);
            Assert.Contains(new Point3(centerChunk - 1, centerChunk - 2, -1), included);
            Assert.Contains(new Point3(centerChunk, centerChunk + 1, 1), included);
            Assert.False(window.Contains(new Point3(centerChunk + 1, centerChunk, 0)));
        }
    }
}
