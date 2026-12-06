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
