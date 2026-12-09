using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Engine;
using Game;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("Engine dispatcher")]
public sealed class WorldMutationAtomicityTest : IDisposable {
    readonly DirectoryInfo m_worlds = Directory.CreateTempSubdirectory("scdev-world-mutation-");
    readonly string m_originalWorlds = WorldsManager.WorldsDirectoryName;
    readonly JsonNode m_originalLanguage = LanguageControl.jsonNode;
    readonly BlockRegistryFixture.TestProject m_project = new(BlockRegistrySnapshot.Empty);

    public WorldMutationAtomicityTest() {
        WorldsManager.WorldsDirectoryName = "system:" + m_worlds.FullName.Replace('\\', '/');
        LanguageControl.jsonNode = JsonNode.Parse("""
            { "WorldPalette": { "Colors": ["白", "浅青", "浅粉", "浅蓝", "浅黄", "浅绿", "浅红", "浅灰", "灰", "青", "紫", "蓝", "棕", "绿", "红", "黑"] } }
            """);
    }

    [Fact]
    public void InvalidNewWorldDoesNotCreateAPlaceholderDirectory() {
        WorldSettings settings = new() { Identity = { Name = "bad\\name" } };

        Assert.Throws<InvalidOperationException>(() => WorldsManager.CreateWorld(settings));

        Assert.Empty(m_worlds.EnumerateFileSystemInfos());
    }

    [Fact]
    public void FailedNewWorldWriteCleansTheStagingDirectoryAndKeepsTheNameAvailable() {
        WorldSettings settings = new() { Identity = { Name = "Broken\u0001" } };

        Assert.Throws<ArgumentException>(() => CreateWorld(settings));

        Assert.Empty(m_worlds.EnumerateFileSystemInfos());
        Assert.Equal("World", Storage.GetFileName(CreateWorld(new WorldSettings { Identity = { Name = "Retry" } }).DirectoryName));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NewWorldIsPublishedOnlyAfterProjectIsComplete(bool supportsDirectoryMove) {
        WorldSettings settings = new() { Identity = { Name = "Published", Seed = "123", CustomWorldSeed = false } };
        WorldInfo info = CreateWorld(settings, supportsDirectoryMove);

        Assert.Equal("World", Storage.GetFileName(info.DirectoryName));
        Assert.Equal(settings.Identity.Name, info.WorldSettings.Identity.Name);
        Assert.Equal(WorldsManager.ProjectFormatVersion, info.SerializationVersion);
        string project = Storage.CombinePaths(info.DirectoryName, "Project.xml");
        ValuesDictionary written = ReadGameInfo(project);
        Assert.Equal(info.DirectoryName, written.GetValue<string>("WorldDirectoryName"));
        Assert.Equal(4558, written.GetValue<int>("WorldSeed"));
        Assert.Empty(m_worlds.EnumerateDirectories(".scdev-world-archive-*"));
    }

    [Fact]
    public async Task ConcurrentCreateAndImportPublishAtDifferentPaths() {
        using MemoryStream importedWorld = new();
        using (ZipArchive archive = new(importedWorld, ZipArchiveMode.Create, leaveOpen: true))
        using (StreamWriter project = new(archive.CreateEntry("Project.xml").Open())) {
            project.Write($"<Project Name=\"Imported\" Version=\"{WorldsManager.ProjectFormatVersion}\" />");
        }
        importedWorld.Position = 0;
        WorldSettings createdSettings = new() { Identity = { Name = "Created" } };
        TaskCompletionSource start = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<WorldInfo> create = Task.Run(async () => {
            await start.Task;
            return CreateWorld(createdSettings);
        });
        Task<string> import = Task.Run(async () => {
            await start.Task;
            return WorldsManager.ImportWorld(importedWorld);
        });

        start.SetResult();
        await Task.WhenAll(create, import);

        string created = (await create).DirectoryName;
        string imported = await import;
        Assert.NotEqual(created, imported);
        Assert.Equal("Created", ReadGameInfo(Storage.CombinePaths(created, "Project.xml")).GetValue<string>("WorldName"));
        Assert.Equal("Imported", (string)XElement.Parse(Storage.ReadAllText(Storage.CombinePaths(imported, "Project.xml"))).Attribute("Name"));
        Assert.Equal(2, m_worlds.EnumerateDirectories().Count());
    }

    [Fact]
    public void ChangeWorldCreatesTheAdventureSnapshotFromTheNewSettings() {
        string world = CreateWorld(new WorldSettings { Identity = { Name = "Original" } }).DirectoryName;
        string projectPath = Storage.CombinePaths(world, "Project.xml");
        string snapshotPath = WorldsManager.MakeSnapshotFilename(world, "AdventureRestart");
        WorldSettings settings = new() { Identity = { Name = "Changed" } };
        settings.Rules.GameMode = GameMode.Adventure;

        WorldsManager.ChangeWorld(world, settings);

        Assert.Equal(GameMode.Adventure, ReadGameInfo(projectPath).GetValue<GameMode>("GameMode"));
        using (Stream file = Storage.OpenFile(snapshotPath, OpenFileMode.Read))
        using (ZipArchive archive = new(file, ZipArchiveMode.Read))
        using (Stream project = Assert.Single(archive.Entries).Open()) {
            Assert.True(XNode.DeepEquals(XElement.Parse(Storage.ReadAllText(projectPath)), XElement.Load(project)));
        }

        settings.Rules.GameMode = GameMode.Survival;
        WorldsManager.ChangeWorld(world, settings);

        Assert.Equal(GameMode.Survival, ReadGameInfo(projectPath).GetValue<GameMode>("GameMode"));
        Assert.False(Storage.FileExists(snapshotPath));
        Assert.Equal("Project.xml", Assert.Single(Storage.ListFileNames(world)));
    }

    [Fact]
    public void AdventureSnapshotFailureRestoresTheOriginalProjectBytes() {
        string world = CreateWorld(new WorldSettings { Identity = { Name = "Original" } }).DirectoryName;
        string project = Storage.CombinePaths(world, "Project.xml");
        byte[] original = Storage.ReadAllBytes(project);
        string snapshotDirectory = WorldsManager.MakeSnapshotFilename(world, "AdventureRestart");
        Storage.CreateDirectory(snapshotDirectory);
        string marker = Storage.CombinePaths(snapshotDirectory, "keep.txt");
        Storage.WriteAllText(marker, "keep");

        WorldSettings changedSettings = new() { Identity = { Name = "New" } };
        changedSettings.Rules.GameMode = GameMode.Adventure;
        Exception failure = Record.Exception(() => WorldsManager.ChangeWorld(world, changedSettings));

        Assert.True(failure is IOException or UnauthorizedAccessException);
        Assert.Equal(original, Storage.ReadAllBytes(project));
        Assert.Equal("keep", Storage.ReadAllText(marker));
        Assert.Equal("Project.xml", Assert.Single(Storage.ListFileNames(world)));
    }

    [Fact]
    public void InvalidSettingsKeepTheOriginalProjectBytes() {
        string world = CreateWorld(new WorldSettings { Identity = { Name = "Original" } }).DirectoryName;
        string project = Storage.CombinePaths(world, "Project.xml");
        byte[] original = Storage.ReadAllBytes(project);

        Assert.Throws<ArgumentException>(() => WorldsManager.ChangeWorld(world, new WorldSettings { Identity = { Name = "Broken\u0001" } }));

        Assert.Equal(original, Storage.ReadAllBytes(project));
        Assert.Equal("Project.xml", Assert.Single(Storage.ListFileNames(world)));
    }

    WorldInfo CreateWorld(WorldSettings settings, bool supportsDirectoryMove = true) => WorldsManager.CreateWorld(settings,
        GameRuntimeServices.ForProject(m_project), WorldsManager.WorldsDirectoryName, supportsDirectoryMove);

    static ValuesDictionary ReadGameInfo(string project) {
        ValuesDictionary values = new();
        values.ApplyOverrides(WorldsManager.GetGameInfoNode(XElement.Parse(Storage.ReadAllText(project))));
        return values;
    }

    public void Dispose() {
        WorldsManager.WorldsDirectoryName = m_originalWorlds;
        LanguageControl.jsonNode = m_originalLanguage;
        m_project.Dispose();
        m_worlds.Delete(recursive: true);
    }
}
