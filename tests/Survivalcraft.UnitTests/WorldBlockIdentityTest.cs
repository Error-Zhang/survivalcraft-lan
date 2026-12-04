using System.Reflection;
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

    public WorldBlockIdentityTest() {
        ReplaceField(typeof(ModsManager), nameof(ModsManager.ModList), new List<ModEntity>());
        ReplaceField(typeof(BlocksManager), nameof(BlocksManager.m_blocks), new Block[1024]);
        ReplaceField(typeof(BlocksManager), nameof(BlocksManager.m_fluidBlocks), new FluidBlock[1024]);
        ReplaceField(typeof(BlocksManager), nameof(BlocksManager.BlockNameToIndex), new Dictionary<string, int>());
        ReplaceField(typeof(BlocksManager), nameof(BlocksManager.BlockIdToClassName), new Dictionary<string, string>());
        ReplaceField(typeof(BlocksManager), nameof(BlocksManager.BlockTypeToIndex), new Dictionary<Type, int>());
        ReplaceField(typeof(BlocksManager), nameof(BlocksManager.BlockTypeToOriginalIndex), new Dictionary<Type, int>());
        ReplaceField(typeof(BlocksManager), nameof(BlocksManager.BlocksAllocateData), new List<BlockAllocateData>());
        ReplaceField(typeof(BlocksManager), "m_blockIndicesById", new Dictionary<string, int>());
        ReplaceField(typeof(BlocksManager), "m_blockIdsByIndex", new string[1024]);
        ReplaceField(typeof(BlocksManager), nameof(BlocksManager.LoadBlocksStaticly), false);
        SetNetworkProject(false);
    }

    [Fact]
    public void SavedChunkKeepsItsBlockAcrossClassRenameAndModReordering() {
        Install(typeof(OriginalBlock), typeof(OtherBlock));
        var world = LoadWorld(new ValuesDictionary { { "341", nameof(OriginalBlock) } });
        Assert.Equal(341, BlocksManager.GetBlockIndexById("example_block"));
        Assert.Equal("example_block", BlocksManager.GetBlockId(341));
        Assert.Null(BlocksManager.GetBlockId(1023));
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
        Assert.Equal(341, BlocksManager.GetBlockIndexById("example_block"));
        Assert.IsType<RenamedBlock>(BlocksManager.Blocks[341]);
        using TerrainChunk restored = new(null, 3, -4);
        codec.DecompressChunkData(restored, before, length);
        Assert.Equal(Terrain.MakeBlockValue(341, 0, 37), restored.GetCellValueFast(0, 70, 0));
        byte[] after = new byte[1 << 20];
        int reopenedLength = codec.CompressChunkData(restored, after);
        Assert.Equal(before[..length], after[..reopenedLength]);
    }

    [Fact]
    public void MissingWorldBlocksAndDuplicateIdentitiesFailBeforePublishingARegistry() {
        Install(typeof(OriginalBlock), typeof(OtherBlock));
        var world = LoadWorld(new ValuesDictionary());
        ValuesDictionary saved = new();
        world.Save(saved);
        int index = BlocksManager.GetBlockIndexById("example_block");
        Install(typeof(OtherBlock), null);
        Assert.Contains("example_block", Assert.Throws<InvalidDataException>(() => LoadWorld(saved)).Message);
        Assert.Equal(index, BlocksManager.GetBlockIndexById("example_block"));
        Install(typeof(OriginalBlock), typeof(RenamedBlock));
        Assert.Contains("Duplicate block resource ID", Assert.Throws<InvalidDataException>(() => LoadWorld(new())).Message);
        Assert.Equal(index, BlocksManager.GetBlockIndexById("example_block"));
    }

    [Fact]
    public void ClientChecksHostBlockIdsBeforeInterpretingTerrainPackets() {
        Install(typeof(OriginalBlock), typeof(OtherBlock));
        var world = LoadWorld(new ValuesDictionary { { "341", nameof(OriginalBlock) } });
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
        Assert.Equal("example_block", BlocksManager.GetBlockId(Terrain.ExtractContents(packet.m_value)));

        Install(typeof(RenamedBlock), typeof(OtherBlock), extra: typeof(ExtraBlock));
        Assert.Contains("extra_block", Assert.Throws<InvalidDataException>(() => LoadWorld(received)).Message);
        Assert.Null(BlocksManager.GetBlockId(BlocksManager.GetBlockIndexById("extra_block")));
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
        BlocksManager.InitializeBlocks(world);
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
        public override IReadOnlyList<string> LegacyClassNames => [nameof(OriginalBlock)];
    }

    public class OtherBlock : CubeBlock {
        public override string ResourceId => "other_block";
    }

    public class ExtraBlock : CubeBlock {
        public override string ResourceId => "extra_block";
    }
}
