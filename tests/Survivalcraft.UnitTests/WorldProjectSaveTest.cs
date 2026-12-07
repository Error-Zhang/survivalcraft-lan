using System.Xml.Linq;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class WorldProjectSaveTest : IDisposable {
    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-project-save-");

    string ProjectPath => "system:" + Path.Combine(m_directory.FullName, "Project.xml").Replace('\\', '/');

    [Fact]
    public void XmlFailurePreservesThePreviousProjectAndRemovesTheStagedFile() {
        const string original = "<Project Version=\"original\" />";
        Storage.WriteAllText(ProjectPath, original);
        XElement invalid = new("Project", new XElement("Data", new string('a', 32768)), new XElement("Invalid", "\u0001"));

        Assert.Throws<ArgumentException>(() => GameManager.WriteProjectXml(ProjectPath, invalid));

        Assert.Equal(original, Storage.ReadAllText(ProjectPath));
        Assert.Equal("Project.xml", Assert.Single(m_directory.EnumerateFiles()).Name);
    }

    [Fact]
    public void CompleteXmlReplacesThePreviousProjectWithoutLeavingAStagedFile() {
        Storage.WriteAllText(ProjectPath, "<Project Version=\"original\" />");
        XElement project = new("Project", new XAttribute("Version", "updated"), new XElement("Data", "saved"));

        GameManager.WriteProjectXml(ProjectPath, project);

        Assert.True(XNode.DeepEquals(project, XElement.Parse(Storage.ReadAllText(ProjectPath))));
        Assert.Equal("Project.xml", Assert.Single(m_directory.EnumerateFiles()).Name);
    }

    [Fact]
    public void ReplacementFailureRemovesTheStagedFile() {
        string existing = Path.Combine(m_directory.FullName, "Project.xml");
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, "marker"), "existing");
        XElement project = new("Project", new XElement("Data", "saved"));

        Exception failure = Record.Exception(() => GameManager.WriteProjectXml(ProjectPath, project));

        Assert.True(failure is IOException or UnauthorizedAccessException);
        Assert.Empty(m_directory.EnumerateFiles());
        Assert.Equal("existing", File.ReadAllText(Path.Combine(existing, "marker")));
    }

    public void Dispose() => m_directory.Delete(recursive: true);
}
