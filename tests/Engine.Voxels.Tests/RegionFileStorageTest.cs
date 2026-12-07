#nullable enable

using System.Buffers.Binary;
using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests;

public sealed class RegionFileStorageTest : IDisposable {
    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-region-");

    [Fact]
    public void RepackPreservesOtherChunksAndReopensTheReplacement() {
        TestFiles files = new(m_directory);
        byte[] initial = [8, 4, 2];
        byte[] second = [3, 5, 7, 9];
        byte[] enlarged = new byte[2048];
        new System.Random(73).NextBytes(enlarged);
        Point2 firstChunk = new(-16, -16);
        Point2 secondChunk = new(-15, -16);
        using (RegionFileStorage storage = new(files)) {
            storage.Save(firstChunk, initial);
            storage.Save(secondChunk, second);
            storage.Save(firstChunk, enlarged);
            Assert.Equal(1, files.MovedReplacements);
            Assert.Equal(enlarged, Read(storage, firstChunk, enlarged.Length));
            Assert.Equal(second, Read(storage, secondChunk, second.Length));
        }

        byte[] written = File.ReadAllBytes(files.PathFor("Region -1,-1.dat"));
        Assert.True(written.AsSpan(0, 4).SequenceEqual("RGN2"u8));
        int firstOffset = BinaryPrimitives.ReadInt32LittleEndian(written.AsSpan(4));
        Assert.True(written.AsSpan(firstOffset, 4).SequenceEqual("CHK3"u8));
        using RegionFileStorage reopened = new(files);
        Assert.Equal(enlarged, Read(reopened, firstChunk, enlarged.Length));
        Assert.Equal(second, Read(reopened, secondChunk, second.Length));
    }

    [Fact]
    public void EvictsLeastRecentlyUsedRegionAndRetriesMissingRegion() {
        TestFiles files = new(m_directory);
        Point2 first = Point2.Zero;
        Point2 second = new(16, 0);
        Point2 third = new(32, 0);
        using RegionFileStorage storage = new(files, maxOpenFiles: 2);
        byte[] data = [1];
        storage.Save(first, data);
        storage.Save(second, data);
        Assert.Equal(data, Read(storage, first, data.Length));
        for (int index = 0; index < 64; index++) {
            Assert.Equal(-1, storage.Load(new Point2(32, 16 * index), new byte[1]));
        }
        Assert.True(files.LatestStreams["Region 0,0.dat"].CanRead);
        Assert.True(files.LatestStreams["Region 1,0.dat"].CanRead);

        storage.Save(third, data);

        Assert.True(files.LatestStreams["Region 0,0.dat"].CanRead);
        Assert.False(files.LatestStreams["Region 1,0.dat"].CanRead);
        Assert.True(files.LatestStreams["Region 2,0.dat"].CanRead);
        Assert.Equal(data, Read(storage, third, data.Length));
        Assert.Equal(data, Read(storage, second, data.Length));
        Assert.False(files.LatestStreams["Region 0,0.dat"].CanRead);
    }

    [Fact]
    public void StartupRecoversPendingReplacementWhenOriginalIsMissing() {
        TestFiles files = new(m_directory);
        string original = files.PathFor("Region 0,0.dat");
        string pending = original + ".new";
        byte[] expected = [2, 4, 6];
        using (RegionFileStorage storage = new(files)) {
            storage.Save(Point2.Zero, expected);
        }
        File.Move(original, pending);
        File.WriteAllBytes(files.PathFor("tmp"), [0]);

        using RegionFileStorage recovered = new(files);

        Assert.Equal(expected, Read(recovered, Point2.Zero, expected.Length));
        Assert.False(File.Exists(pending));
        Assert.False(File.Exists(files.PathFor("tmp")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetriesRegionCreationAfterInitialHeaderFailure(bool failOnFlush) {
        TestFiles files = new(m_directory);
        using RegionFileStorage storage = new(files);
        files.FailInitialHeaderOnFlush = failOnFlush;
        byte[] data = [2, 4, 6];
        const string regionName = "Region 0,0.dat";

        Assert.Same(files.HeaderFailure, Assert.Throws<IOException>(() => storage.Save(Point2.Zero, data)));
        Assert.False(files.LatestStreams[regionName].CanWrite);
        Assert.False(files.Exists(regionName));
        Assert.Equal(-1, storage.Load(Point2.Zero, new byte[data.Length]));

        storage.Save(Point2.Zero, data);
        Assert.Equal(data, Read(storage, Point2.Zero, data.Length));
    }

    [Fact]
    public void PreservesExistingRegionWhenItsHeaderCannotBeRead() {
        TestFiles files = new(m_directory);
        byte[] content = [1, 2, 3];
        string region = files.PathFor("Region 0,0.dat");
        File.WriteAllBytes(region, content);
        using RegionFileStorage storage = new(files);

        Assert.Throws<InvalidDataException>(() => storage.Save(Point2.Zero, [4, 5, 6]));
        Assert.Equal(content, File.ReadAllBytes(region));
    }

    [Fact]
    public void RejectsEntryExtendingPastTheEndOfFile() {
        TestFiles files = new(m_directory);
        byte[] region = new byte[2058];
        "RGN2"u8.CopyTo(region);
        BinaryPrimitives.WriteInt32LittleEndian(region.AsSpan(4), 2052);
        BinaryPrimitives.WriteInt32LittleEndian(region.AsSpan(8), 8);
        "CHK3"u8.CopyTo(region.AsSpan(2052));
        File.WriteAllBytes(files.PathFor("Region 0,0.dat"), region);
        using RegionFileStorage storage = new(files);

        Assert.Throws<InvalidDataException>(() => storage.Load(Point2.Zero, new byte[8]));
    }

    [Fact]
    public void VerticalSectionsShareOneHandleBudgetAndReopenIndependently() {
        TestFiles files = new(m_directory);
        Point3 below = new(-1, -4, -17);
        Point3 above = new(-1, 8, -17);
        Point3 untouched = new(-1, 9, -17);
        VoxelValue value = new(4095, 15, VoxelValue.MaximumData);
        using (VoxelSectionStorage storage = new(files, maxOpenFiles: 1)) {
            Assert.False(storage.TryLoad(below, out _));
            storage.Save(below, new VoxelChunk(below, value));
            Assert.True(files.LatestStreams["Region -1,-4,-2.dat"].CanRead);
            storage.Save(above, null);
            Assert.False(files.LatestStreams["Region -1,-4,-2.dat"].CanRead);
            Assert.True(files.LatestStreams["Region -1,8,-2.dat"].CanRead);
        }

        using (VoxelSectionStorage reopened = new(files, maxOpenFiles: 1)) {
            Assert.True(reopened.TryLoad(below, out VoxelChunk? section));
            Assert.NotNull(section);
            Assert.Equal(below, section.Coordinates);
            Assert.Equal(new VoxelValue(4095, 0, VoxelValue.MaximumData), section.GetCell(0));
            Assert.True(reopened.TryLoad(above, out VoxelChunk? empty));
            Assert.Null(empty);
            Assert.False(reopened.TryLoad(untouched, out _));
        }
    }

    [Fact]
    public void VerticalStoreRejectsTrailingData() {
        TestFiles files = new(m_directory);
        Point3 coordinates = new(3, -1, 33);
        using (RegionFileStorage rawStorage = new(files)) {
            rawStorage.Save(coordinates, [0, 123]);
        }
        using VoxelSectionStorage storage = new(files);

        Assert.Throws<InvalidDataException>(() => storage.TryLoad(coordinates, out _));
    }

    public void Dispose() => m_directory.Delete(recursive: true);

    static byte[] Read(RegionFileStorage storage, Point2 chunk, int length) {
        byte[] bytes = new byte[length];
        Assert.Equal(length, storage.Load(chunk, bytes));
        return bytes;
    }

    sealed class TestFiles(DirectoryInfo directory) : IRegionFileSystem {
        public readonly Dictionary<string, Stream> LatestStreams = [];
        public int MovedReplacements;
        public bool? FailInitialHeaderOnFlush;
        public IOException HeaderFailure { get; } = new("Initial region header failure.");

        public Stream? OpenExisting(string name) => Exists(name) ? Open(name, FileMode.Open) : null;

        public Stream Create(string name) {
            if (FailInitialHeaderOnFlush is not bool failOnFlush) {
                return Open(name, FileMode.Create);
            }
            FailInitialHeaderOnFlush = null;
            Stream stream = new HeaderFaultStream(PathFor(name), failOnFlush, HeaderFailure);
            LatestStreams[name] = stream;
            return stream;
        }

        public IEnumerable<string> ListFiles() => directory.EnumerateFiles().Select(file => file.Name);

        public bool Exists(string name) => File.Exists(PathFor(name));

        public void Delete(string name) => File.Delete(PathFor(name));

        public void Move(string sourceName, string destinationName) {
            if (sourceName.EndsWith(".new", StringComparison.Ordinal)) {
                MovedReplacements++;
            }
            File.Move(PathFor(sourceName), PathFor(destinationName), overwrite: true);
        }

        public string PathFor(string name) => Path.Combine(directory.FullName, name);

        Stream Open(string name, FileMode mode) {
            Stream stream = File.Open(PathFor(name), mode, FileAccess.ReadWrite, FileShare.Read);
            LatestStreams[name] = stream;
            return stream;
        }
    }

    sealed class HeaderFaultStream(string path, bool failOnFlush, IOException error)
        : FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read) {
        public override void Write(ReadOnlySpan<byte> buffer) {
            if (!failOnFlush) {
                base.Write(buffer[..(buffer.Length / 2)]);
                throw error;
            }
            base.Write(buffer);
        }

        public override void Flush() {
            base.Flush();
            if (failOnFlush) {
                throw error;
            }
        }
    }
}
