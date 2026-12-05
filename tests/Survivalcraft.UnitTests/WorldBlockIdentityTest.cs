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
        using TerrainChunk chunk = new(null, 3, -4);
        using TerrainSerializer23 codec = new();
        chunk.SetCellValueFast(0, 70, 0, Terrain.MakeBlockValue(341, 0, 37));
        byte[] before = new byte[1 << 20];
        int length = codec.CompressChunkData(chunk, before);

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
        using TerrainChunk restored = new(null, 3, -4);
        codec.DecompressChunkData(restored, before, length);
        Assert.Equal(Terrain.MakeBlockValue(341, 0, 37), restored.GetCellValueFast(0, 70, 0));
        byte[] after = new byte[1 << 20];
        int reopenedLength = codec.CompressChunkData(restored, after);
        Assert.Equal(before[..length], after[..reopenedLength]);
    }

    [Fact]
    public void FurniturePackResolvesMaterialsInTheDestinationWorldAndKeepsCellState() {
        const int sourceIndex = 341;
        const int targetIndex = 462;
        string id = "example_block";
        Install(typeof(OriginalBlock), typeof(OtherBlock));
        LoadWorld(new ValuesDictionary { { "BlockIds", new ValuesDictionary { { sourceIndex.ToString(), id } } } });

        int paintedValue = Terrain.MakeBlockValue(sourceIndex, 7, 37);
        int rotatedValue = Terrain.MakeBlockValue(sourceIndex, 0, 15);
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
            Assert.Equal(Terrain.MakeBlockValue(targetIndex, 7, 37), design.GetValue(0));
            Assert.Equal(design.GetValue(0), design.GetValue(1));
            Assert.Equal(0, design.GetValue(2));
            Assert.Same(loaded[1], design.LinkedDesign);
        }, design => {
            Assert.Equal("Second", design.Name);
            Assert.Equal(Terrain.MakeBlockValue(targetIndex, 0, 15), design.GetValue(0));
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
    public void FormerResourceIdCannotReplaceAnActiveId() {
        Install(typeof(OriginalBlock), null);
        LoadWorld(new());
        BlockRegistrySnapshot previous = BlockRegistry.Current;
        ModsManager.ModList.Add(new YamlFixtureMod("""
            fixture.yaml:first:
              Kind: Cube
              FormerIds: ['fixture.yaml:second']
            fixture.yaml:second:
              Kind: Cube
            """) {
            modInfo = new ModInfo { PackageName = "fixture.yaml" }
        });

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => LoadWorld(new()));
        Assert.Contains("FormerIds entry 'fixture.yaml:second' is already registered", error.Message);
        Assert.Same(previous, BlockRegistry.Current);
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
        int value = Terrain.MakeBlockValue(index);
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

        TerrainChangeCellPacket sent = new(47, 70, -3, Terrain.MakeBlockValue(341, 0, 37));
        PacketStreamWriter writer = new();
        sent.Serialize(new PacketSerializer(writer));
        TerrainChangeCellPacket packet = new();
        packet.Serialize(new PacketSerializer(new PacketStreamReader(writer.Data())));
        Assert.Equal(sent.m_value, packet.m_value);
        Assert.Equal("example_block", BlockRegistry.Current.GetBlockId(Terrain.ExtractContents(packet.m_value)));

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
        SubsystemBlocksManager world = new() { m_savedValuesDictionary = values };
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

        public override BlockDrawDemand GetDrawDemand(int value, SubsystemTerrain terrain) => BlockDrawDemand.Flat;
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
