using System.IO.Compression;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public class WorldRecoveryTest : IDisposable {
    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-world-recovery-");

    [Fact]
    public void RepairRestoresCurrentProjectBackup() {
        string backup = $"<Project Name=\"GameProject\" Version=\"{WorldsManager.ProjectFormatVersion}\"><Subsystems /></Project>";
        File.WriteAllText(ProjectPath, "<broken");
        File.WriteAllText(Path.Combine(m_directory.FullName, "Project.bak"), backup);

        WorldsManager.RepairWorldIfNeeded(m_directory.FullName);

        Assert.Equal(backup, File.ReadAllText(ProjectPath));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("2.4")]
    [InlineData("3")]
    public void RepairRejectsOldProjectWithoutRewritingIt(string version) {
        string project = $"<Project Name=\"GameProject\" Version=\"{version}\" />";
        File.WriteAllText(ProjectPath, project);

        Assert.Throws<InvalidDataException>(() => WorldsManager.RepairWorldIfNeeded(m_directory.FullName));

        Assert.Equal(project, File.ReadAllText(ProjectPath));
    }

    [Fact]
    public void RestoreRejectsOldSnapshotBeforeReplacingTheCurrentProject() {
        string project = $"<Project Name=\"GameProject\" Version=\"{WorldsManager.ProjectFormatVersion}\" />";
        File.WriteAllText(ProjectPath, project);
        string snapshotPath = WorldsManager.MakeSnapshotFilename(m_directory.FullName, "AdventureRestart");
        using (Stream snapshot = File.Create(snapshotPath))
        using (ZipArchive archive = new(snapshot, ZipArchiveMode.Create, leaveOpen: true))
        using (Stream entry = archive.CreateEntry("Project.xml").Open()) {
            entry.Write("<Project Name=\"GameProject\" Version=\"2\" />"u8);
        }

        Assert.Throws<InvalidDataException>(() => WorldsManager.RestoreWorldFromSnapshot(m_directory.FullName, "AdventureRestart"));
        Assert.Equal(project, File.ReadAllText(ProjectPath));
    }

    [Fact]
    public void RestoreKeepsRegionFilesInTheirThreeDimensionalStorageDirectory() {
        const string region = "Region -1,3,2.dat";
        byte[] expected = [2, 4, 6, 8];
        using MemoryStream snapshot = new();
        using (ZipArchive archive = new(snapshot, ZipArchiveMode.Create, leaveOpen: true))
        using (Stream entry = archive.CreateEntry($"Regions3D/{region}").Open()) {
            entry.Write(expected);
        }
        snapshot.Position = 0;

        WorldsManager.UnpackWorld(m_directory.FullName, snapshot, false);

        Assert.Equal(expected, File.ReadAllBytes(Path.Combine(m_directory.FullName, "Regions3D", region)));
    }

    [Fact]
    public void UnpackReadsForwardOnlyArchivesAndKeepsTheInputOpen() {
        using MemoryStream snapshot = new();
        using (ZipArchive archive = new(snapshot, ZipArchiveMode.Create, leaveOpen: true))
        using (Stream entry = archive.CreateEntry("Regions3D/region.dat").Open()) {
            entry.Write("section"u8);
        }
        using ForwardOnlyStream input = new(snapshot.ToArray());

        WorldsManager.UnpackWorld(m_directory.FullName, input, false);

        Assert.True(input.CanRead);
        Assert.Equal("section", File.ReadAllText(Path.Combine(m_directory.FullName, "Regions3D", "region.dat")));
    }

    [Fact]
    public void RestoreChecksAllEntryPathsBeforeReplacingTheCurrentWorld() {
        string project = $"<Project Name=\"GameProject\" Version=\"{WorldsManager.ProjectFormatVersion}\" />";
        string marker = Path.Combine(m_directory.FullName, "original.dat");
        File.WriteAllText(ProjectPath, project);
        File.WriteAllText(marker, "original");
        string snapshotPath = WorldsManager.MakeSnapshotFilename(m_directory.FullName, "AdventureRestart");
        using (ZipArchive archive = ZipFile.Open(snapshotPath, ZipArchiveMode.Create)) {
            using (StreamWriter entry = new(archive.CreateEntry("Project.xml").Open())) {
                entry.Write(project);
            }
            using Stream invalidEntry = archive.CreateEntry("Regions3D//invalid.dat").Open();
            invalidEntry.WriteByte(1);
        }

        Assert.Throws<InvalidDataException>(() => WorldsManager.RestoreWorldFromSnapshot(m_directory.FullName, "AdventureRestart"));

        Assert.Equal(project, File.ReadAllText(ProjectPath));
        Assert.Equal("original", File.ReadAllText(marker));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RestoreKeepsCurrentWorldAndSnapshotsWhenAnEntryIsDamaged(bool supportsDirectoryMove) {
        string world = m_directory.CreateSubdirectory("World").FullName;
        string project = Path.Combine(world, "Project.xml");
        string region = Path.Combine(world, "original.dat");
        string snapshot = WorldsManager.MakeSnapshotFilename(world, "AdventureRestart");
        File.WriteAllText(project, CurrentProject("original"));
        File.WriteAllText(region, "original region");
        byte[] corrupt = CreateWorldArchive(corruptRegion: true);
        File.WriteAllBytes(snapshot, corrupt);

        Assert.Throws<InvalidDataException>(() => WorldsManager.RestoreWorldFromSnapshot(world, "AdventureRestart", supportsDirectoryMove));

        Assert.Equal(CurrentProject("original"), File.ReadAllText(project));
        Assert.Equal("original region", File.ReadAllText(region));
        Assert.Equal(corrupt, File.ReadAllBytes(snapshot));
        Assert.Equal(world, Assert.Single(Directory.GetDirectories(m_directory.FullName)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RestorePublishesCompleteWorldAndKeepsExistingSnapshots(bool supportsDirectoryMove) {
        string world = m_directory.CreateSubdirectory("World").FullName;
        string project = Path.Combine(world, "Project.xml");
        string oldRegion = Path.Combine(world, "original.dat");
        string snapshot = WorldsManager.MakeSnapshotFilename(world, "AdventureRestart");
        string nested = Directory.CreateDirectory(Path.Combine(world, "backups")).FullName;
        string other = WorldsManager.MakeSnapshotFilename(nested, "Older");
        File.WriteAllText(project, CurrentProject("original"));
        File.WriteAllText(oldRegion, "original region");
        File.WriteAllText(other, "original nested snapshot");
        byte[] archive = CreateWorldArchive(corruptRegion: false);
        File.WriteAllBytes(snapshot, archive);

        WorldsManager.RestoreWorldFromSnapshot(world, "AdventureRestart", supportsDirectoryMove);

        Assert.Equal(CurrentProject("restored"), File.ReadAllText(project));
        Assert.Equal("prepared region", File.ReadAllText(Path.Combine(world, "Regions3D", "region.dat")));
        Assert.Equal("original nested snapshot", File.ReadAllText(other));
        Assert.Equal(archive, File.ReadAllBytes(snapshot));
        Assert.False(File.Exists(oldRegion));
        Assert.Equal(world, Assert.Single(Directory.GetDirectories(m_directory.FullName)));
    }

    [Fact]
    public void CopyRestoreKeepsACompleteBackupWhenPublishingAndRollbackFail() {
        if (!OperatingSystem.IsWindows()) {
            return;
        }
        string world = m_directory.CreateSubdirectory("World").FullName;
        string project = Path.Combine(world, "Project.xml");
        string locked = Path.Combine(world, "locked.dat");
        string marker = Path.Combine(world, ".scdev-world-publishing");
        string snapshot = WorldsManager.MakeSnapshotFilename(world, "AdventureRestart");
        File.WriteAllText(project, CurrentProject("original"));
        File.WriteAllText(locked, "original region");
        byte[] archive = CreateWorldArchive(corruptRegion: false);
        File.WriteAllBytes(snapshot, archive);
        using FileStream open = File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.Read);

        IOException error = Assert.Throws<IOException>(() => WorldsManager.RestoreWorldFromSnapshot(world, "AdventureRestart", false));

        string transactionName = File.ReadAllText(marker);
        string transaction = Path.Combine(m_directory.FullName, transactionName);
        string backup = Path.Combine(transaction, "original");
        Assert.Contains($"{transactionName}/original", error.Message);
        Assert.Equal(CurrentProject("original"), File.ReadAllText(Path.Combine(backup, "Project.xml")));
        Assert.Equal("original region", File.ReadAllText(Path.Combine(backup, "locked.dat")));
        Assert.Equal(archive, File.ReadAllBytes(Path.Combine(backup, "AdventureRestart.snapshot")));
        Assert.Null(WorldsManager.GetWorldInfo(world));

        open.Dispose();
        WorldsManager.RecoverInterruptedWorldRestores(m_directory.FullName, supportsDirectoryMove: false);

        Assert.Equal(CurrentProject("original"), File.ReadAllText(project));
        Assert.Equal("original region", File.ReadAllText(locked));
        Assert.Equal(archive, File.ReadAllBytes(snapshot));
        Assert.False(File.Exists(marker));
        Assert.False(Directory.Exists(transaction));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MoveRecoveryOnlyPublishesTheValidOldWorldWhenItsPathIsFree(bool alreadyPublished) {
        string world = Path.Combine(m_directory.FullName, "World");
        string transaction = CreateInterruptedRestore("World", "move");
        Directory.CreateDirectory(Path.Combine(transaction, "prepared"));
        File.WriteAllText(Path.Combine(transaction, "prepared", "Project.xml"), CurrentProject("new"));
        if (alreadyPublished) {
            Directory.CreateDirectory(world);
            File.WriteAllText(Path.Combine(world, "Project.xml"), CurrentProject("already published"));
        }

        WorldsManager.RecoverInterruptedWorldRestores(m_directory.FullName, supportsDirectoryMove: true);
        WorldsManager.RecoverInterruptedWorldRestores(m_directory.FullName, supportsDirectoryMove: true);

        Assert.Equal(CurrentProject(alreadyPublished ? "already published" : "original"), File.ReadAllText(Path.Combine(world, "Project.xml")));
        Assert.Equal(alreadyPublished, Directory.Exists(transaction));
    }

    [Fact]
    public void RecoveryLeavesUnrelatedStagingAndAmbiguousOrInvalidWorldsAlone() {
        CreateInterruptedRestore("World", "move");
        CreateInterruptedRestore("World", "move");
        string damaged = CreateInterruptedRestore("Damaged", "move");
        File.WriteAllText(Path.Combine(damaged, "original", "Project.xml"), "<invalid");
        string import = CreateInterruptedRestore("Import", "move", ".scdev-world-archive-");

        WorldsManager.RecoverInterruptedWorldRestores(m_directory.FullName, supportsDirectoryMove: true);

        Assert.False(Directory.Exists(Path.Combine(m_directory.FullName, "World")));
        Assert.False(Directory.Exists(Path.Combine(m_directory.FullName, "Damaged")));
        Assert.False(Directory.Exists(Path.Combine(m_directory.FullName, "Import")));
        Assert.True(Directory.Exists(import));
        Assert.Equal(4, Directory.GetDirectories(m_directory.FullName).Length);
    }

    [Fact]
    public void CopyRecoveryRequiresTheWorldAndMarkerToMatchTheSameTransaction() {
        string world = m_directory.CreateSubdirectory("World").FullName;
        string project = Path.Combine(world, "Project.xml");
        string marker = Path.Combine(world, ".scdev-world-publishing");
        string ownTransaction = CreateInterruptedRestore("World", "copy");
        string otherTransaction = CreateInterruptedRestore("OtherWorld", "copy");
        File.WriteAllText(project, CurrentProject("partial"));
        File.WriteAllText(marker, Path.GetFileName(otherTransaction));

        WorldsManager.RecoverInterruptedWorldRestores(m_directory.FullName, supportsDirectoryMove: false);

        Assert.Equal(CurrentProject("partial"), File.ReadAllText(project));
        Assert.Equal(Path.GetFileName(otherTransaction), File.ReadAllText(marker));
        File.WriteAllText(marker, Path.GetFileName(ownTransaction));

        WorldsManager.RecoverInterruptedWorldRestores(m_directory.FullName, supportsDirectoryMove: false);

        Assert.Equal(CurrentProject("original"), File.ReadAllText(project));
        Assert.False(File.Exists(marker));
        Assert.False(Directory.Exists(ownTransaction));
        Assert.True(Directory.Exists(otherTransaction));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ImportPublishesOnlyACompleteWorldAndKeepsTheSourceOpen(bool corruptRegion, bool supportsDirectoryMove) {
        using ForwardOnlyStream input = new(CreateWorldArchive(corruptRegion));

        if (corruptRegion) {
            Assert.Throws<InvalidDataException>(() => WorldsManager.ImportWorld(input, m_directory.FullName, supportsDirectoryMove));
            Assert.Empty(Directory.GetFileSystemEntries(m_directory.FullName));
        }
        else {
            string world = WorldsManager.ImportWorld(input, m_directory.FullName, supportsDirectoryMove);
            Assert.Equal(CurrentProject("restored"), File.ReadAllText(Path.Combine(world, "Project.xml")));
            Assert.Equal("prepared region", File.ReadAllText(Path.Combine(world, "Regions3D", "region.dat")));
            Assert.Equal(Path.GetFullPath(world), Assert.Single(Directory.GetDirectories(m_directory.FullName)));
        }
        Assert.True(input.CanRead);
    }

    [Fact]
    public void TakeWorldSnapshotKeepsThePreviousSnapshotWhenPackingFails() {
        const string snapshotName = "AdventureRestart";
        string snapshot = WorldsManager.MakeSnapshotFilename(m_directory.FullName, snapshotName);
        File.WriteAllText(snapshot, "previous snapshot");

        Assert.Throws<InvalidOperationException>(() => WorldsManager.TakeWorldSnapshot(m_directory.FullName, snapshotName));

        Assert.Equal("previous snapshot", File.ReadAllText(snapshot));
        Assert.Equal(Path.GetFullPath(snapshot), Assert.Single(Directory.GetFiles(m_directory.FullName)));
    }

    [Fact]
    public void PackWritesRelativeRegionPathsAndKeepsTheOutputOpen() {
        string directory = Path.Combine(m_directory.FullName, "Regions3D");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "region.dat"), "section");
        using MemoryStream output = new();

        WorldsManager.PackWorld(m_directory.FullName, output, null, false);

        Assert.True(output.CanWrite);
        output.Position = 0;
        using ZipArchive archive = new(output, ZipArchiveMode.Read, leaveOpen: true);
        ZipArchiveEntry entry = Assert.Single(archive.Entries);
        Assert.Equal("Regions3D/region.dat", entry.FullName);
        using StreamReader reader = new(entry.Open());
        Assert.Equal("section", reader.ReadToEnd());
    }

    string ProjectPath => Path.Combine(m_directory.FullName, "Project.xml");

    static string CurrentProject(string name) => $"<Project Name=\"{name}\" Version=\"{WorldsManager.ProjectFormatVersion}\" />";

    string CreateInterruptedRestore(string world, string operation, string prefix = ".scdev-world-restore-") {
        string transaction = m_directory.CreateSubdirectory(prefix + Guid.NewGuid().ToString("N")).FullName;
        string backup = Directory.CreateDirectory(Path.Combine(transaction, "original")).FullName;
        File.WriteAllText(Path.Combine(transaction, "world-restore"), $"{operation}\n{world}");
        File.WriteAllText(Path.Combine(backup, "Project.xml"), CurrentProject("original"));
        return transaction;
    }

    static byte[] CreateWorldArchive(bool corruptRegion) {
        using MemoryStream stream = new();
        using (ZipArchive archive = new(stream, ZipArchiveMode.Create, leaveOpen: true)) {
            using (StreamWriter writer = new(archive.CreateEntry("Project.xml").Open())) {
                writer.Write(CurrentProject("restored"));
            }
            using (Stream region = archive.CreateEntry("Regions3D/region.dat", CompressionLevel.NoCompression).Open()) {
                region.Write("prepared region"u8);
            }
            using Stream nestedSnapshot = archive.CreateEntry("backups/Older.snapshot").Open();
            nestedSnapshot.Write("archive copy"u8);
        }
        byte[] bytes = stream.ToArray();
        if (corruptRegion) {
            int offset = bytes.AsSpan().IndexOf("prepared region"u8);
            Assert.True(offset >= 0);
            bytes[offset] ^= 1;
        }
        return bytes;
    }

    public void Dispose() => m_directory.Delete(recursive: true);

    sealed class ForwardOnlyStream(byte[] data) : MemoryStream(data) {
        public override bool CanSeek => false;

        public override long Position {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    }
}
