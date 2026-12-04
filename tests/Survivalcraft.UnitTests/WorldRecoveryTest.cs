using System.Xml.Linq;
using Engine;
using Game;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public class WorldRecoveryTest : IDisposable {
    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-world-recovery-");

    [Fact]
    public void RepairRestoresBackupBeforeTryingTerrainRecovery() {
        const string backup = "<Project Name=\"GameProject\"><Subsystems /></Project>";
        File.WriteAllText(ProjectPath, "<broken");
        File.WriteAllText(Path.Combine(m_directory.FullName, "Project.bak"), backup);

        WorldsManager.RepairWorldIfNeeded(m_directory.FullName);

        Assert.Equal(backup, File.ReadAllText(ProjectPath));
    }

    [Fact]
    public void RepairRebuildsProjectAndUpgradesLegacyTerrain() {
        const int chunkX = 3;
        const int chunkZ = -4;
        const int chunkOffset = (TerrainSerializer14.MaxChunks + 1) * 3 * sizeof(int);
        string chunksPath = Path.Combine(m_directory.FullName, TerrainSerializer14.ChunksFileName);
        using (FileStream chunks = File.Create(chunksPath)) {
            TerrainSerializer14.WriteTOCEntry(chunks, chunkX, chunkZ, chunkOffset);
            chunks.Position = chunkOffset;
            TerrainSerializer14.WriteChunkHeader(chunks, chunkX, chunkZ);
            // Legacy chunks contain 16×16×128 two-byte cells and 16×16 four-byte shafts.
            chunks.SetLength(chunks.Position + 16 * 16 * (128 * sizeof(short) + sizeof(int)));
        }
        File.WriteAllText(ProjectPath, "<broken");

        WorldsManager.RepairWorldIfNeeded(m_directory.FullName);
        string recoveredVersion = (string)XElement.Load(ProjectPath).Attribute("Version");
        var converters = VersionsManager.FindTransform(recoveredVersion, VersionsManager.SerializationVersion,
            VersionsManager.m_versionConverters, 0);
        Assert.NotEmpty(converters);
        foreach (VersionConverter converter in converters) {
            converter.ConvertWorld(m_directory.FullName);
        }

        XElement project = XElement.Load(ProjectPath);
        Assert.Equal(VersionsManager.SerializationVersion, (string)project.Attribute("Version"));
        Assert.Equal("GameProject", (string)project.Attribute("Name"));
        XElement gameInfo = WorldsManager.GetGameInfoNode(project);
        ValuesDictionary settings = new();
        settings.ApplyOverrides(gameInfo);
        Assert.Equal("RecoveredWorld", settings.GetValue<string>("WorldName"));
        Assert.Equal(GameMode.Creative, settings.GetValue<GameMode>("GameMode"));
        ValuesDictionary players = new();
        players.ApplyOverrides(WorldsManager.GetPlayersNode(project));
        Vector3 spawnPosition = players.GetValue<ValuesDictionary>("Players").GetValue<ValuesDictionary>("1")
            .GetValue<Vector3>("SpawnPosition");
        Assert.Equal(new Vector3(chunkX * 16, 255, chunkZ * 16), spawnPosition);
        using TerrainSerializer23 serializer = new(m_directory.FullName);
        using TerrainChunk chunk = new(null, chunkX, chunkZ);
        Assert.True(serializer.LoadChunkData(chunk));
    }

    string ProjectPath => Path.Combine(m_directory.FullName, "Project.xml");

    public void Dispose() => m_directory.Delete(recursive: true);
}
