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

        File.WriteAllBytes(files.PathFor("Region 0,2,0.dat"), region);
        using VoxelSectionStorage sections = new(files);
        Assert.Throws<InvalidDataException>(() => sections.HasSectionRecord(new Point3(0, 2, 0)));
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
            Assert.False(storage.HasSectionRecord(below));
            storage.Save(below, new VoxelChunk(below, value));
            Assert.True(storage.HasSectionRecord(below));
            Assert.True(files.LatestStreams["Region -1,-4,-2.dat"].CanRead);
            storage.Save(above, null);
            Assert.True(storage.HasSectionRecord(above));
            Assert.False(files.LatestStreams["Region -1,-4,-2.dat"].CanRead);
            Assert.True(files.LatestStreams["Region -1,8,-2.dat"].CanRead);
        }

        using (VoxelSectionStorage reopened = new(files, maxOpenFiles: 1)) {
            Assert.True(reopened.HasSectionRecord(below));
            Assert.True(reopened.TryLoad(below, out VoxelChunk? section));
            Assert.NotNull(section);
            Assert.Equal(below, section.Coordinates);
            Assert.Equal(new VoxelValue(4095, 0, VoxelValue.MaximumData), section.GetCell(0));
            Assert.True(reopened.HasSectionRecord(above));
            Assert.False(reopened.HasSectionRecord(new Point3(-2, above.Y, above.Z)));
            Assert.True(reopened.TryLoad(above, out VoxelChunk? empty));
            Assert.Null(empty);
            Assert.False(reopened.HasSectionRecord(untouched));
            Assert.False(reopened.TryLoad(untouched, out _));
        }
    }

    [Fact]
    public void SectionPresenceDoesNotReadTheChunkPayload() {
        TestFiles files = new(m_directory);
        Point3 coordinates = new(0, 2, 0);
        using (VoxelSectionStorage storage = new(files)) {
            storage.Save(coordinates, null);
        }
        string path = files.PathFor("Region 0,2,0.dat");
        byte[] region = File.ReadAllBytes(path);
        int payloadOffset = BinaryPrimitives.ReadInt32LittleEndian(region.AsSpan(sizeof(uint)));
        region[payloadOffset] = 0;
        File.WriteAllBytes(path, region);

        using VoxelSectionStorage reopened = new(files);
        Assert.True(reopened.HasSectionRecord(coordinates));
        Assert.Throws<InvalidDataException>(() => reopened.TryLoad(coordinates, out _));
    }

    [Fact]
    public void SectionPresencePropagatesOpenFailures() {
        TestFiles files = new(m_directory);
        using VoxelSectionStorage storage = new(files);
        IOException error = new("Region could not be opened.");
        files.OpenFailure = error;

        Assert.Same(error, Assert.Throws<IOException>(() => storage.HasSectionRecord(Point3.Zero)));
    }

    [Fact]
    public void OpenRegionReusesDirectoryEntriesAcrossPresenceLoadAndSave() {
        TestFiles files = new(m_directory);
        Point3 coordinates = new(0, 2, 0);
        using (VoxelSectionStorage storage = new(files)) {
            storage.Save(coordinates, null);
        }

        files.Reads.Clear();
        using VoxelSectionStorage reopened = new(files);
        Assert.True(reopened.HasSectionRecord(coordinates));
        Assert.True(reopened.HasSectionRecord(coordinates));
        Assert.False(reopened.HasSectionRecord(new Point3(1, 2, 0)));
        Assert.False(reopened.HasSectionRecord(new Point3(1, 2, 0)));
        Assert.Equal(new (long, int)[] { (0, 4), (4, 8), (12, 8) }, files.Reads);

        files.Reads.Clear();
        Assert.True(reopened.TryLoad(coordinates, out VoxelChunk? air));
        Assert.Null(air);
        Assert.Equal(new (long, int)[] { (2052, 4), (2056, 1) }, files.Reads);

        files.Reads.Clear();
        reopened.Save(coordinates, null);
        reopened.Save(new Point3(1, 2, 0), null);
        Assert.True(reopened.HasSectionRecord(new Point3(1, 2, 0)));
        Assert.Equal((4L, 2048), Assert.Single(files.Reads));
    }

    [Fact]
    public void DirectoryCorruptionIsReportedForTheRequestedEntryUntilSaveValidatesEveryEntry() {
        TestFiles files = new(m_directory);
        Point3 valid = new(0, 2, 0);
        Point3 corrupt = new(1, 2, 0);
        using (VoxelSectionStorage storage = new(files)) {
            storage.Save(valid, null);
        }
        string path = files.PathFor("Region 0,2,0.dat");
        byte[] region = File.ReadAllBytes(path);
        BinaryPrimitives.WriteInt32LittleEndian(region.AsSpan(12), region.Length);
        BinaryPrimitives.WriteInt32LittleEndian(region.AsSpan(16), 1);
        File.WriteAllBytes(path, region);

        using (VoxelSectionStorage reopened = new(files)) {
            Assert.True(reopened.HasSectionRecord(valid));
            Assert.Throws<InvalidDataException>(() => reopened.HasSectionRecord(corrupt));
            Assert.True(reopened.TryLoad(valid, out _));
            Assert.Throws<InvalidDataException>(() => reopened.Save(valid, null));
            Assert.True(reopened.HasSectionRecord(valid));
        }
        Assert.Equal(region, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedWritesInvalidateCachedDirectoryWithoutReopeningTheRegion(bool failOnFlush) {
        TestFiles files = new(m_directory);
        Point3 existing = new(0, 2, 0);
        Point3 attempted = new(1, 2, 0);
        using VoxelSectionStorage storage = new(files);
        storage.Save(existing, null);
        Assert.False(storage.HasSectionRecord(attempted));
        Stream handle = files.LatestStreams["Region 0,2,0.dat"];

        files.FailOnWritePosition = failOnFlush ? null : 12;
        files.FailNextFlush = failOnFlush;
        Assert.Same(files.WriteFailure, Assert.Throws<IOException>(() => storage.Save(attempted, null)));

        files.Reads.Clear();
        if (failOnFlush) {
            Assert.True(storage.HasSectionRecord(attempted));
            Assert.True(storage.TryLoad(attempted, out VoxelChunk? air));
            Assert.Null(air);
        }
        else {
            Assert.Throws<InvalidDataException>(() => storage.HasSectionRecord(attempted));
        }
        Assert.Contains((12L, 8), files.Reads);
        Assert.True(storage.HasSectionRecord(existing));
        Assert.Contains((4L, 8), files.Reads);
        Assert.Same(handle, files.LatestStreams["Region 0,2,0.dat"]);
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
        byte[] offsets = new byte[VoxelChunk.Size * VoxelChunk.Size];
        Array.Fill(offsets, (byte)255);
        Assert.Throws<InvalidDataException>(() => storage.TryCopyTopmostBlockOffsets(coordinates, offsets));
        Assert.All(offsets, value => Assert.Equal((byte)255, value));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StoredSectionCanBeArchivedWithoutLightAndReadBeforeRestoring(bool indexed) {
        TestFiles files = new(m_directory);
        Point2 column = new(-2, 3);
        Point3 coordinates = new(column.X, -4, column.Y);
        Point3 empty = new(column.X, -3, column.Y);
        Point3 uniform = new(column.X, -2, column.Y);
        Point3 missing = new(column.X, -1, column.Y);
        VoxelSectionArchive archive = new(column, -4, 4);
        VoxelValue block = new(4095, 13, VoxelValue.MaximumData);
        VoxelValue airWithState = new(0, 14, 182);
        VoxelChunk source = new(coordinates);
        if (indexed) {
            for (int i = 0; i < VoxelChunk.CellCount; i += 7) {
                source.SetCell(i, i % 3 == 0 ? block : airWithState);
            }
        }
        else {
            source.SetCell(8, 5, 13, block);
            source.SetCell(8, 6, 13, airWithState);
        }

        using (VoxelSectionStorage storage = new(files)) {
            storage.Save(coordinates, source);
            storage.Save(empty, null);
            storage.Save(uniform, new VoxelChunk(uniform, airWithState));
            Assert.True(storage.TryLoadIntoArchive(coordinates, archive));
            Assert.True(storage.TryLoadIntoArchive(empty, archive));
            Assert.True(storage.TryLoadIntoArchive(uniform, archive));
            Assert.False(storage.TryLoadIntoArchive(missing, archive));
        }

        byte[] scratch = new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
        archive.Park(missing.Y, new VoxelChunk(missing, block), scratch);
        Assert.Equal(block, archive.ReadCell(missing.Y, 0));
        Assert.True(archive.TryGetUniformValue(uniform.Y, out VoxelValue archivedUniform));
        Assert.Equal(new VoxelValue(airWithState.BlockId, data: airWithState.Data), archivedUniform);
        Assert.True(archive.TryRestore(empty.Y, out VoxelChunk? explicitAir));
        Assert.Null(explicitAir);
        Assert.True(archive.TryGetUniformValue(empty.Y, out VoxelValue archivedAir));
        Assert.Equal(default, archivedAir);
        Assert.True(archive.TryRestore(coordinates.Y, out VoxelChunk? restored));
        Assert.NotNull(restored);
        Assert.False(archive.TryGetUniformValue(coordinates.Y, out _));

        VoxelValue[] shaft = new VoxelValue[VoxelChunk.Size];
        for (int z = 0; z < VoxelChunk.Size; z++) {
            for (int x = 0; x < VoxelChunk.Size; x++) {
                Assert.True(archive.TryFindTopmostBlock(coordinates.Y, x, z, out int y));
                Assert.Equal(source.FindTopmostBlock(x, z), y);
                Assert.True(archive.TryCopyShaft(coordinates.Y, x, z, shaft));
                for (int localY = 0; localY < VoxelChunk.Size; localY++) {
                    int index = ((z * VoxelChunk.Size + x) * VoxelChunk.Size) + localY;
                    VoxelValue cell = source.GetCell(index);
                    VoxelValue expected = new(cell.BlockId, data: cell.Data);
                    Assert.Equal(expected, shaft[localY]);
                    Assert.Equal(expected, archive.ReadCell(coordinates.Y, index));
                    Assert.Equal(expected, restored.GetCell(index));
                }
            }
        }
    }

    [Fact]
    public void InvalidArchiveImportLeavesPreviousSlotIntact() {
        TestFiles files = new(m_directory);
        Point2 column = new(3, 7);
        Point3 coordinates = new(column.X, 0, column.Y);
        Point3 missing = new(column.X, 1, column.Y);
        VoxelSectionArchive archive = new(column, 0, 2);
        VoxelValue previous = new(7, 8, 9);
        archive.Park(0, new VoxelChunk(coordinates, previous), new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight]);
        VoxelChunk source = new(coordinates);
        for (int i = 0; i < VoxelChunk.CellCount; i += 2) {
            source.SetCell(i, previous);
        }
        byte[] encoded = new byte[VoxelChunkCodec.MaximumEncodedSize + 1];
        int length = VoxelChunkCodec.Write(encoded, source);
        encoded[length - 1] = 128;
        using (RegionFileStorage rawStorage = new(files)) {
            rawStorage.Save(coordinates, encoded.AsSpan(0, length));
            rawStorage.Save(missing, [0, 1]);
        }
        using VoxelSectionStorage storage = new(files);

        Assert.Throws<InvalidDataException>(() => storage.TryLoadIntoArchive(coordinates, archive));
        Assert.Equal(previous, archive.ReadCell(0, VoxelChunk.CellCount - 1));
        Assert.Throws<InvalidDataException>(() => storage.TryLoadIntoArchive(missing, archive));
        Assert.False(archive.TryRestore(1, out _));
    }

    [Fact]
    public void VerticalStoreCopiesTopmostOffsetsFromMixedRuns() {
        TestFiles files = new(m_directory);
        Point3 coordinates = new(-3, 14, 9);
        VoxelChunk section = new(coordinates);
        VoxelValue block = new(4095, 13, VoxelValue.MaximumData);
        for (int index = 5; index < 19 * VoxelChunk.Size + 6; index++) {
            section.SetCell(index, block);
        }
        section.SetCell(3, 14, 1, new VoxelValue(0, 15, 7));
        section.SetCell(4, 0, 1, block);
        section.SetCell(15, 15, 15, block);
        using (VoxelSectionStorage storage = new(files)) {
            storage.Save(coordinates, section);
        }

        const int shaftCount = VoxelChunk.Size * VoxelChunk.Size;
        byte[] offsets = new byte[shaftCount + 1];
        Array.Fill(offsets, (byte)255);
        using VoxelSectionStorage reopened = new(files);
        Assert.True(reopened.TryCopyTopmostBlockOffsets(coordinates, offsets));

        for (int shaft = 0; shaft < shaftCount; shaft++) {
            int localY = VoxelChunk.Size - 1;
            while (localY >= 0 && section.GetCell(shaft * VoxelChunk.Size + localY).BlockId == 0) {
                localY--;
            }
            Assert.Equal(localY + 1, offsets[shaft]);
        }
        Assert.Equal((byte)255, offsets[shaftCount]);
    }

    [Fact]
    public void VerticalStoreDistinguishesMissingAndSavedAirTopmostOffsets() {
        TestFiles files = new(m_directory);
        Point3 solid = new(2, 10, 3);
        Point3 empty = new(3, 10, 3);
        Point3 airWithData = new(4, 10, 3);
        Point3 missing = new(5, 10, 3);
        byte[] offsets = new byte[VoxelChunk.Size * VoxelChunk.Size];
        Array.Fill(offsets, (byte)255);
        using VoxelSectionStorage storage = new(files);
        storage.Save(solid, new VoxelChunk(solid, new VoxelValue(4095, 0, 15)));
        storage.Save(empty, null);
        storage.Save(airWithData, new VoxelChunk(airWithData, new VoxelValue(0, 15, 7)));

        Assert.False(storage.TryCopyTopmostBlockOffsets(missing, offsets));
        Assert.All(offsets, value => Assert.Equal((byte)255, value));
        Assert.True(storage.TryCopyTopmostBlockOffsets(solid, offsets));
        Assert.All(offsets, value => Assert.Equal((byte)VoxelChunk.Size, value));
        Assert.True(storage.TryCopyTopmostBlockOffsets(empty, offsets));
        Assert.All(offsets, value => Assert.Equal((byte)0, value));
        Array.Fill(offsets, (byte)255);
        Assert.True(storage.TryCopyTopmostBlockOffsets(airWithData, offsets));
        Assert.All(offsets, value => Assert.Equal((byte)0, value));
        Assert.Throws<ArgumentOutOfRangeException>("destination",
            () => storage.TryCopyTopmostBlockOffsets(empty, new byte[offsets.Length - 1]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VerticalStoreRejectsIncompleteOrOversizedRunsWithoutPublishingTopmostOffsets(bool oversized) {
        TestFiles files = new(m_directory);
        Point3 coordinates = new(1, -1, 0);
        byte[] encoded = new byte[VoxelChunkCodec.MaximumEncodedSize];
        encoded[0] = 2;
        int size = 1 + VoxelRunCodec.Write(encoded.AsSpan(1), new VoxelValue(4095), 1);
        int remaining = VoxelChunk.CellCount + (oversized ? 1 : -1) - 1;
        while (remaining > 0) {
            int count = Math.Min(remaining, VoxelRunCodec.MaximumRunLength);
            size += VoxelRunCodec.Write(encoded.AsSpan(size), default, count);
            remaining -= count;
        }
        using (RegionFileStorage rawStorage = new(files)) {
            rawStorage.Save(coordinates, encoded.AsSpan(0, size));
        }

        using VoxelSectionStorage storage = new(files);
        byte[] offsets = new byte[VoxelChunk.Size * VoxelChunk.Size];
        Array.Fill(offsets, (byte)255);
        InvalidDataException loadError = Assert.Throws<InvalidDataException>(() => storage.TryLoad(coordinates, out _));
        InvalidDataException summaryError = Assert.Throws<InvalidDataException>(
            () => storage.TryCopyTopmostBlockOffsets(coordinates, offsets));
        Assert.Equal(loadError.Message, summaryError.Message);
        Assert.All(offsets, value => Assert.Equal((byte)255, value));
    }

    public void Dispose() => m_directory.Delete(recursive: true);

    static byte[] Read(RegionFileStorage storage, Point2 chunk, int length) {
        byte[] bytes = new byte[length];
        Assert.Equal(length, storage.Load(chunk, bytes));
        return bytes;
    }

    sealed class TestFiles(DirectoryInfo directory) : IRegionFileSystem {
        public readonly Dictionary<string, Stream> LatestStreams = [];
        public readonly List<(long Offset, int Count)> Reads = [];
        public int MovedReplacements;
        public bool? FailInitialHeaderOnFlush;
        public IOException? OpenFailure;
        public long? FailOnWritePosition;
        public bool FailNextFlush;
        public IOException HeaderFailure { get; } = new("Initial region header failure.");
        public IOException WriteFailure { get; } = new("Region write failure.");

        public Stream? OpenExisting(string name) {
            if (OpenFailure != null) {
                throw OpenFailure;
            }
            return Exists(name) ? Open(name, FileMode.Open) : null;
        }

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
            Stream stream = new TrackedStream(PathFor(name), mode, this);
            LatestStreams[name] = stream;
            return stream;
        }
    }

    sealed class TrackedStream(string path, FileMode mode, TestFiles files)
        : FileStream(path, mode, FileAccess.ReadWrite, FileShare.Read) {
        public override int Read(Span<byte> buffer) {
            long offset = Position;
            int count = base.Read(buffer);
            files.Reads.Add((offset, count));
            return count;
        }

        public override void Write(ReadOnlySpan<byte> buffer) {
            if (Position == files.FailOnWritePosition) {
                files.FailOnWritePosition = null;
                base.Write(buffer[..sizeof(int)]);
                throw files.WriteFailure;
            }
            base.Write(buffer);
        }

        public override void Flush() {
            base.Flush();
            if (files.FailNextFlush) {
                files.FailNextFlush = false;
                throw files.WriteFailure;
            }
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
