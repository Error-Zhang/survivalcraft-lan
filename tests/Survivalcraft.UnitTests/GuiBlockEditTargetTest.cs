using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class GuiBlockEditTargetTest {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EditDispatchRequiresAResidentAndStillEditableTarget(bool client) {
        const int editableId = VoxelValue.MaximumBlockId;
        const int fixedId = 1;
        using BlockRegistryFixture registry = BlockRegistryFixture.Install(
            (BuiltInBlocks.Air, new AirBlock()),
            (editableId, new EditabilityBlock(true)),
            (fixedId, new EditabilityBlock(false)));
        BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
        RecordingEditBehavior recorder = new();
        SubsystemBlockBehavior[][] byContents = new SubsystemBlockBehavior[Terrain.ContentsMask + 1][];
        byContents[editableId] = [recorder];
        byContents[fixedId] = [recorder];
        SubsystemBlockBehaviors behaviors = new() { m_blockBehaviorsByContents = byContents };
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(behaviors);
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        using Terrain world = new();
        SubsystemTerrain terrain = new() { m_project = project, Terrain = world };
        terrain.BindDependencies();
        using TerrainUpdater updater = new(terrain);
        terrain.TerrainUpdater = updater;
        ComponentPlayer player = new();
        ComponentGui gui = new() { m_subsystemTerrain = terrain, m_subsystemBlockBehaviors = behaviors, m_componentPlayer = player };

        TerrainColumn column = world.AllocateColumn(0, 0);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = client ? 3u : 1u;
        column.NetworkSectionMask = client ? 1u : 3u;
        Point3 target = new(5, TerrainColumn.SliceHeight, 7);
        long editableValue = Terrain.MakeBlockValue(editableId, 12, VoxelValue.MaximumData);
        world.SetCellValueFast(target, editableValue);
        Assert.Equal(editableValue, world.GetCellValue(target));

        Func<bool> previousClient = NetworkManager.IsClientRunningFunc;
        try {
            NetworkManager.IsClientRunningFunc = () => client;
            Assert.False(gui.TryEditHighlightedBlock(target));
            Assert.Empty(recorder.Edits);

            column.ResidentSectionMask = 3u;
            column.NetworkSectionMask = 3u;
            Assert.True(gui.TryEditHighlightedBlock(target));
            Assert.Equal((target, editableValue, player), Assert.Single(recorder.Edits));

            world.SetCellValueFast(target, Terrain.MakeBlockValue(fixedId, 12, VoxelValue.MaximumData));
            Assert.False(gui.TryEditHighlightedBlock(target));
            Assert.Single(recorder.Edits);
        }
        finally {
            NetworkManager.IsClientRunningFunc = previousClient;
        }
    }

    sealed class EditabilityBlock(bool editable) : CubeBlock {
        public override bool IsEditable_(long value) => editable && Terrain.ExtractData(value) == VoxelValue.MaximumData;
    }

    sealed class RecordingEditBehavior : SubsystemBlockBehavior {
        public List<(Point3 Target, long Value, ComponentPlayer Player)> Edits { get; } = [];

        public override bool OnEditBlock(int x, int y, int z, long value, ComponentPlayer componentPlayer) {
            Edits.Add((new Point3(x, y, z), value, componentPlayer));
            return true;
        }
    }
}
