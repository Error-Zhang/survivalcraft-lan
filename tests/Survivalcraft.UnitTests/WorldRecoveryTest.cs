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

    [Fact]
    public void RepairRejectsOldProjectWithoutRewritingIt() {
        const string project = "<Project Name=\"GameProject\" Version=\"2.4\" />";
        File.WriteAllText(ProjectPath, project);

        Assert.Throws<InvalidDataException>(() => WorldsManager.RepairWorldIfNeeded(m_directory.FullName));

        Assert.Equal(project, File.ReadAllText(ProjectPath));
    }

    string ProjectPath => Path.Combine(m_directory.FullName, "Project.xml");

    public void Dispose() => m_directory.Delete(recursive: true);
}
