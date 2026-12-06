using System.Reflection;
using System.Text;
using System.Xml.Linq;
using Game;
using Game.Network;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[CollectionDefinition("World block table", DisableParallelization = true)]
public class WorldBlockTableCollection { }

[Collection("World block table")]
public class WorldBlockIdentityTest : IDisposable {
    readonly List<Action> m_restore = [];
    readonly IDisposable m_registry;
    DirectoryInfo? m_sectionWorld;

    public WorldBlockIdentityTest() {
        ReplaceField(typeof(ModsManager), nameof(ModsManager.ModList), new List<ModEntity>());
        m_registry = BlockRegistryFixture.Install();
        SetNetworkProject(false);
    }

    [Fact]
    public void SavedChunkKeepsItsBlockAcrossClassRenameAndModReordering() {
        Install(typeof(OriginalBlock), typeof(OtherBlock));
        var world = LoadWorld(new ValuesDictionary { { "BlockIds", new ValuesDictionary { { "341", "example_block" } } } });
        Assert.Equal(341, BlockRegistry.Current.GetBlockIndexById("example_block"));
        Assert.Equal("example_block", BlockRegistry.Current.GetBlockId(341));
        Assert.Null(BlockRegistry.Current.GetBlockId(1023));
        using TerrainColumn chunk = new(null, 3, -4);
        m_sectionWorld = Directory.CreateTempSubdirectory("scdev-world-block-identity-");
        chunk.SetCellValueFast(0, 70, 0, Terrain.MakeBlockValue(341, 0, 37));
        using (TerrainStore writer = new(m_sectionWorld.FullName)) {
            writer.SaveChunkData(chunk);
        }
        string fileName = Path.Combine(m_sectionWorld.FullName, "Regions3D", "Region 0,4,-1.dat");
        byte[] before = File.ReadAllBytes(fileName);

        ValuesDictionary saved = new();
        world.Save(saved);
        XElement xml = new("Values");
        saved.Save(xml);
        ValuesDictionary reopened = new();
        reopened.ApplyOverrides(xml);
        Install(typeof(RenamedBlock), typeof(OtherBlock), reverse: true);
        LoadWorld(reopened);
        Assert.Equal(341, BlockRegistry.Current.GetBlockIndexById("example_block"));
        Assert.IsType<RenamedBlock>(BlockRegistry.Current.Blocks[341]);
        using TerrainColumn restored = new(null, 3, -4);
        using (TerrainStore reader = new(m_sectionWorld.FullName)) {
            Assert.True(reader.LoadChunkData(restored));
            Assert.Equal(Terrain.MakeBlockValue(341, 0, 37), restored.GetCellValueFast(0, 70, 0));
            reader.SaveChunkData(restored);
        }
        Assert.Equal(before, File.ReadAllBytes(fileName));
    }

    [Fact]
    public void FurniturePackResolvesMaterialsInTheDestinationWorldAndKeepsCellState() {
        const int sourceIndex = 1341;
        const int targetIndex = 3462;
        const int paintedData = 0x3FF25;
        const int rotatedData = 0x2FF0F;
        string id = "example_block";
        Install(typeof(OriginalBlock), typeof(OtherBlock));
        LoadWorld(new ValuesDictionary { { "BlockIds", new ValuesDictionary { { sourceIndex.ToString(), id } } } });

        long paintedValue = Terrain.MakeBlockValue(sourceIndex, 7, paintedData);
        long rotatedValue = Terrain.MakeBlockValue(sourceIndex, 0, rotatedData);
        FurnitureDesign first = new(null) { Index = 4, Name = "First" };
        FurnitureDesign second = new(null) { Index = 5, Name = "Second" };
        first.LinkedDesign = second;
        first.SetValues(2, [paintedValue, paintedValue, 0, 0, 0, 0, 0, 0]);
        second.SetValues(2, [rotatedValue, 0, 0, 0, 0, 0, 0, 0]);
        using MemoryStream pack = new();
        typeof(FurniturePacksManager).GetMethod("WriteFurniturePack", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [pack, new[] { first, second }]);

        Install(typeof(RenamedBlock), typeof(OtherBlock), reverse: true);
        LoadWorld(new ValuesDictionary { { "BlockIds", new ValuesDictionary {
            { sourceIndex.ToString(), "other_block" }, { targetIndex.ToString(), id }
        } } });
        pack.Position = 0;
        List<FurnitureDesign> loaded = FurniturePacksManager.LoadFurniturePack(null, pack);
        Assert.Collection(loaded, design => {
            Assert.Equal("First", design.Name);
            Assert.Equal(Terrain.MakeBlockValue(targetIndex, 7, paintedData), design.GetValue(0));
            Assert.Equal(design.GetValue(0), design.GetValue(1));
            Assert.Equal(0, design.GetValue(2));
            Assert.Same(loaded[1], design.LinkedDesign);
        }, design => {
            Assert.Equal("Second", design.Name);
            Assert.Equal(Terrain.MakeBlockValue(targetIndex, 0, rotatedData), design.GetValue(0));
        });

        Install(typeof(OtherBlock), null);
        LoadWorld(new ValuesDictionary());
        pack.Position = 0;
        Assert.Contains(id, Assert.Throws<InvalidDataException>(() => FurniturePacksManager.LoadFurniturePack(null, pack)).Message);
    }

    [Fact]
    public void MissingWorldBlocksAndDuplicateIdentitiesFailBeforePublishingARegistry() {
        Install(typeof(OriginalBlock), typeof(OtherBlock));
        var world = LoadWorld(new ValuesDictionary());
        ValuesDictionary saved = new();
        world.Save(saved);
        int index = BlockRegistry.Current.GetBlockIndexById("example_block");
        Install(typeof(OtherBlock), null);
        Assert.Contains("example_block", Assert.Throws<InvalidDataException>(() => LoadWorld(saved)).Message);
        Assert.Equal(index, BlockRegistry.Current.GetBlockIndexById("example_block"));
        Install(typeof(OriginalBlock), typeof(RenamedBlock));
        Assert.Contains("Duplicate block resource ID", Assert.Throws<InvalidDataException>(() => LoadWorld(new())).Message);
        Assert.Equal(index, BlockRegistry.Current.GetBlockIndexById("example_block"));
    }

    [Fact]
    public void InvalidYamlReferenceLeavesThePreviousWorldTableAvailable() {
        Install(typeof(OriginalBlock), typeof(OtherBlock));
        LoadWorld(new ValuesDictionary { { "BlockIds", new ValuesDictionary { { "341", "example_block" } } } });
        BlockRegistrySnapshot previous = BlockRegistry.Current;
        ModsManager.ModList.Add(new YamlFixtureMod("""
            fixture.yaml:slab:
              Kind: Slab
              Parameters:
                FullBlock: 'fixture.yaml:missing'
            """) {
            modInfo = new ModInfo { PackageName = "fixture.yaml" }
        });

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => LoadWorld(
            new ValuesDictionary { { "BlockIds", new ValuesDictionary { { "462", "example_block" } } } }));

        Assert.Contains("fixture.yaml:missing", error.Message);
        Assert.Equal(341, BlockRegistry.Current.GetBlockIndexById("example_block"));
        Assert.Same(previous, BlockRegistry.Current);
        Assert.Equal(-1, BlockRegistry.Current.GetBlockIndexById("fixture.yaml:slab"));
    }

    [Fact]
    public void SuccessfulReloadPublishesIndependentRegistryTables() {
        Install(typeof(OriginalBlock), typeof(OtherBlock));
        SubsystemBlocksManager previousWorld = LoadWorld(new ValuesDictionary { { "BlockIds", new ValuesDictionary { { "341", "example_block" } } } });

        BlockRegistrySnapshot previous = BlockRegistry.Current;
        Block previousExample = previous.Blocks[341];

        Install(typeof(RenamedBlock), null);
        LoadWorld(new ValuesDictionary { { "BlockIds", new ValuesDictionary { { "462", "example_block" } } } });

        BlockRegistrySnapshot current = BlockRegistry.Current;
        Assert.NotSame(previous, current);
        Assert.Equal(341, previous.GetBlockIndexById("example_block"));
        Assert.Same(previousExample, previous.GetBlock<OriginalBlock>());
        Assert.Equal("example_block", previous.GetBlockId(341));
        Assert.Equal(462, current.GetBlockIndexById("example_block"));
        Assert.Null(current.GetBlockId(341));
        Assert.IsType<RenamedBlock>(current.Blocks[462]);
        Assert.Null(current.GetBlock<OriginalBlock>());
        Assert.Equal(-1, current.GetBlockIndexById("other_block"));

        ValuesDictionary saved = new();
        previousWorld.Save(saved);
        Assert.Equal("example_block", saved.GetValue<ValuesDictionary>("BlockIds").GetValue<string>("341"));
    }

    [Fact]
    public void ReloadInvalidatesDrawDemandWhenAWorldReusesAnIndex() {
        const int index = 341;
        long value = Terrain.MakeBlockValue(index);
        Install(typeof(OriginalBlock), null);
        LoadWorld(new ValuesDictionary { { "BlockIds", new ValuesDictionary { { "341", "example_block" } } } });
        Assert.Same(BlockDrawDemand.Cube, BlockRenderer.GetBlockDrawDemand(value, null));

        Install(typeof(FlatDemandBlock), null);
        LoadWorld(new ValuesDictionary { { "BlockIds", new ValuesDictionary { { "341", "flat_block" } } } });
        Assert.Same(BlockDrawDemand.Flat, BlockRenderer.GetBlockDrawDemand(value, null));
    }

    [Fact]
    public void ClientChecksHostBlockIdsBeforeInterpretingTerrainPackets() {
        Install(typeof(OriginalBlock), typeof(OtherBlock));
        var world = LoadWorld(new ValuesDictionary { { "BlockIds", new ValuesDictionary { { "341", "example_block" } } } });
        ValuesDictionary saved = new();
        world.Save(saved);
        ValuesDictionary received = new();
        received.ApplyOverridesUseMessagePack(saved.ToMessagePack());
        SetNetworkProject(true);
        Install(typeof(RenamedBlock), typeof(OtherBlock), reverse: true);
        LoadWorld(received);

        long value = Terrain.MakeBlockValue(341, 0, 37);
        TerrainChangeCellListPacket sent = new([new CellChange { X = 47, Y = 70, Z = -3, Value = value }]);
        using PacketStreamWriter writer = new();
        sent.Serialize(new PacketSerializer(writer));
        TerrainChangeCellListPacket packet = new();
        using PacketStreamReader reader = new(writer.Data());
        packet.Serialize(new PacketSerializer(reader));
        long decoded = Assert.Single(packet.cellChanges).Value;
        Assert.Equal(value, decoded);
        Assert.Equal("example_block", BlockRegistry.Current.GetBlockId(Terrain.ExtractContents(decoded)));

        Install(typeof(RenamedBlock), typeof(OtherBlock), extra: typeof(ExtraBlock));
        Assert.Contains("extra_block", Assert.Throws<InvalidDataException>(() => LoadWorld(received)).Message);
        Assert.Null(BlockRegistry.Current.GetBlockId(BlockRegistry.Current.GetBlockIndexById("extra_block")));
    }

    static void Install(Type first, Type second, bool reverse = false, Type extra = null) {
        ModsManager.ModList.Clear();
        ModsManager.ModList.Add(CreateMod("fixture.base", typeof(TestAirBlock)));
        if (reverse && second != null) {
            ModsManager.ModList.Add(CreateMod("fixture.b", second));
        }
        ModsManager.ModList.Add(CreateMod("fixture.a", first));
        if (!reverse && second != null) {
            ModsManager.ModList.Add(CreateMod("fixture.b", second));
        }
        if (extra != null) {
            ModsManager.ModList.Add(CreateMod("fixture.extra", extra));
        }
    }

    static ModEntity CreateMod(string name, Type block) => new() {
        modInfo = new ModInfo { PackageName = name },
        BlockTypes = [block]
    };

    static SubsystemBlocksManager LoadWorld(ValuesDictionary values) {
        SubsystemBlocksManager world = new() {
            m_project = new BlockRegistryFixture.TestProject(BlockRegistry.Current),
            m_savedValuesDictionary = values
        };
        BlockRegistry.InitializeBlocks(world);
        return world;
    }

    void ReplaceField(Type type, string name, object value) {
        FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        object previous = field.GetValue(null);
        m_restore.Add(() => field.SetValue(null, previous));
        field.SetValue(null, value);
    }

    void SetNetworkProject(bool value) {
        PropertyInfo property = typeof(GameManager).GetProperty(nameof(GameManager.IsNetworkProject));
        object previous = property.GetValue(null);
        m_restore.Add(() => property.SetValue(null, previous));
        property.SetValue(null, value);
    }

    public void Dispose() {
        m_sectionWorld?.Delete(recursive: true);
        m_registry.Dispose();
        foreach (Action action in m_restore.AsEnumerable().Reverse()) {
            action();
        }
    }

    public class TestAirBlock : AirBlock {
        public override bool IsIndexDynamic => false;
        public override string ResourceId => "air";
    }

    public class OriginalBlock : CubeBlock {
        public override string ResourceId => "example_block";
    }

    public class RenamedBlock : CubeBlock {
        public override string ResourceId => "example_block";
    }

    public class OtherBlock : CubeBlock {
        public override string ResourceId => "other_block";
    }

    public class ExtraBlock : CubeBlock {
        public override string ResourceId => "extra_block";
    }

    public class FlatDemandBlock : CubeBlock {
        public override string ResourceId => "flat_block";

        public override BlockDrawDemand GetDrawDemand(long value, SubsystemTerrain terrain) => BlockDrawDemand.Flat;
    }

    sealed class YamlFixtureMod(string yaml) : ModEntity {
        public override void GetFiles(string extension, Action<string, Stream> action) {
            if (extension != ".yml") {
                return;
            }
            using MemoryStream stream = new(Encoding.UTF8.GetBytes(yaml));
            action("Assets/Blocks/fixture.yaml/010-Construction.yml", stream);
        }
    }
}
