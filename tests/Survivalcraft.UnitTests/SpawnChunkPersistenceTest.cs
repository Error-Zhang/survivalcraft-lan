using System.Xml.Linq;
using Engine;
using Game;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public class SpawnChunkPersistenceTest {
    [Fact]
    public void SavedSpawnXmlPreservesModDataAndSectionBoundaryPosition() {
        SubsystemSpawn source = new();
        SpawnChunk chunk = source.GetOrCreateSpawnChunk(new Point2(-2, 3));
        chunk.LastVisitedTime = 123.5;
        chunk.IsSpawned = true;
        SpawnEntityData original = new() {
            EntityId = 278,
            TemplateName = "Animal",
            Position = new Vector3(-23.625f, 15.975f, 49.125f),
            ConstantSpawn = true,
            Data = "状态,附加值;内容\n<测试>"
        };
        chunk.SpawnsData.Add(original);

        XElement xml = new("Subsystem");
        ValuesDictionary values = new();
        source.Save(values);
        values.Save(xml);
        ValuesDictionary decoded = new();
        decoded.ApplyOverrides(XElement.Parse(xml.ToString()));

        SpawnChunk saved = Load(decoded).GetSpawnChunk(chunk.Point);
        SpawnEntityData entity = Assert.Single(saved.SpawnsData);
        Assert.True(saved.IsSpawned);
        Assert.Equal(chunk.LastVisitedTime, saved.LastVisitedTime);
        Assert.Equal(original.EntityId, entity.EntityId);
        Assert.Equal(original.TemplateName, entity.TemplateName);
        Assert.Equal(original.Position, entity.Position);
        Assert.Equal(original.ConstantSpawn, entity.ConstantSpawn);
        Assert.Equal(original.Data, entity.Data);
    }

    [Fact]
    public void ExistingWorldRecordRewritesToStructuredFieldsOnSave() {
        ValuesDictionary root = new();
        ValuesDictionary chunks = new();
        ValuesDictionary chunk = new();
        root.SetValue("Chunks", chunks);
        chunks.SetValue("-2,3", chunk);
        chunk.SetValue("IsSpawned", true);
        chunk.SetValue("LastVisitedTime", 24d);
        chunk.SetValue("SpawnsData", "Animal,-23.6,15.9,49.1,True,state,278;");

        SubsystemSpawn subsystem = Load(root);
        Assert.Equal(278, Assert.Single(subsystem.GetSpawnChunk(new Point2(-2, 3)).SpawnsData).EntityId);

        ValuesDictionary saved = new();
        subsystem.Save(saved);
        ValuesDictionary records = saved.GetValue<ValuesDictionary>("Chunks").GetValue<ValuesDictionary>("-2,3");
        Assert.IsType<ValuesDictionary>(records["SpawnsData"]);
    }

    static SubsystemSpawn Load(ValuesDictionary data) {
        Project project = new();
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemPlayers());
        project.RegisterSubsystem(new SubsystemGameWidgets());
        project.RegisterSubsystem(new SubsystemTerrain());
        project.RegisterSubsystem(new SubsystemTime());
        SubsystemSpawn subsystem = new() { m_project = project };
        subsystem.Load(data);
        return subsystem;
    }
}
