using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class FluidSectionWaitTest {
    static readonly Point3 s_lower = new(7, TerrainColumn.SliceHeight - 1, 8);
    static readonly Point3 s_upper = s_lower + Point3.UnitY;

    [Fact]
    public void SourceWaitsForLowerSectionAndSpreadsAfterSectionReady() {
        using Fixture fixture = new(1u << 1);
        long source = fixture.SetWater(s_upper, level: 0, isTop: true);
        fixture.Behavior.QueueUpdateForTesting(s_upper);

        fixture.Behavior.SpreadFluid();

        Assert.Equal(source, fixture.ReadCell(s_upper));
        Assert.Equal(0L, fixture.ReadCell(s_lower));
        Assert.Empty(fixture.TerrainSubsystem.ChangedCells);
        Assert.Empty(fixture.TerrainSubsystem.DestroyedCells);
        Assert.False(fixture.Behavior.HasQueuedUpdatesForTesting);

        fixture.PublishSectionContaining(s_lower);
        fixture.Behavior.SpreadFluid();

        Assert.Equal(source, fixture.ReadCell(s_upper));
        long falling = fixture.ReadCell(s_lower);
        Assert.Equal(Fixture.WaterId, Terrain.ExtractContents(falling));
        Assert.Equal(1, FluidBlock.GetLevel(Terrain.ExtractData(falling)));
        Assert.Equal(s_lower, Assert.Single(fixture.TerrainSubsystem.ChangedCells));
    }

    [Fact]
    public void WeakFlowRetainsItsLevelWhileWaitingForCoveringWater() {
        using Fixture fixture = new(1);
        long weakFlow = fixture.SetWater(s_lower, level: 3, isTop: true);
        fixture.PlaceStone(s_lower - Point3.UnitY);
        fixture.PlaceStone(s_lower - Point3.UnitX);
        fixture.PlaceStone(s_lower + Point3.UnitX);
        fixture.PlaceStone(s_lower - Point3.UnitZ);
        fixture.PlaceStone(s_lower + Point3.UnitZ);
        fixture.Behavior.QueueUpdateForTesting(s_lower);

        fixture.Behavior.SpreadFluid();

        Assert.Equal(weakFlow, fixture.ReadCell(s_lower));
        Assert.Empty(fixture.TerrainSubsystem.ChangedCells);
        Assert.Empty(fixture.TerrainSubsystem.DestroyedCells);
        Assert.False(fixture.Behavior.HasQueuedUpdatesForTesting);

        long coveringWater = fixture.SetWater(s_upper, level: 0, isTop: true);
        fixture.PublishSectionContaining(s_upper);
        fixture.Behavior.SpreadFluid();

        long covered = fixture.ReadCell(s_lower);
        Assert.Equal(Terrain.ReplaceData(weakFlow, FluidBlock.SetIsTop(Terrain.ExtractData(weakFlow), false)), covered);
        Assert.Equal(coveringWater, fixture.ReadCell(s_upper));
        Assert.Empty(fixture.TerrainSubsystem.ChangedCells);
        Assert.Empty(fixture.TerrainSubsystem.DestroyedCells);
    }

    sealed class Fixture : IDisposable {
        public const int WaterId = 1;
        const int StoneId = 2;

        readonly Func<bool> m_previousClient = NetworkManager.IsClientRunningFunc;
        readonly BlockRegistryFixture m_registry;
        readonly TerrainColumn m_column;
        readonly TerrainUpdater m_updater;

        public Fixture(uint residentSections) {
            WaterBlock water = new() { BlockIndex = WaterId, m_theSameFluidsByIndex = new bool[Terrain.ContentsMask + 1] };
            water.m_theSameFluidsByIndex[WaterId] = true;
            m_registry = BlockRegistryFixture.Install((BuiltInBlocks.Air, new OpenAir()), (WaterId, water), (StoneId, new Stone()));
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem(new SubsystemTime());
            project.RegisterSubsystem(new SubsystemAudio());
            project.RegisterSubsystem(new SubsystemAmbientSounds());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            project.RegisterSubsystem(TerrainSubsystem);
            TerrainSubsystem.BindDependencies();
            m_updater = new TerrainUpdater(TerrainSubsystem);
            TerrainSubsystem.TerrainUpdater = m_updater;
            m_column = TerrainSubsystem.Terrain.AllocateColumn(0, 0);
            m_column.UsesLocalSectionStreaming = true;
            m_column.ResidentSectionMask = residentSections;
            Behavior = new SubsystemWaterBlockBehavior { SubsystemTerrain = TerrainSubsystem, FluidBlockForTesting = water };
            project.RegisterSubsystem(Behavior);
            Behavior.Load(new());
            NetworkManager.IsClientRunningFunc = static () => false;
        }

        public RecordingTerrain TerrainSubsystem { get; } = new() { Terrain = new Terrain() };
        public SubsystemWaterBlockBehavior Behavior { get; }

        public long SetWater(Point3 cell, int level, bool isTop) {
            int data = FluidBlock.SetIsTop(FluidBlock.SetLevel(0, level), isTop);
            long value = Terrain.MakeBlockValue(WaterId, 0, data);
            TerrainSubsystem.Terrain.SetCellValueFast(cell, value);
            return value;
        }

        public void PlaceStone(Point3 cell) => TerrainSubsystem.Terrain.SetCellValueFast(cell, Terrain.MakeBlockValue(StoneId));

        public long ReadCell(Point3 cell) => TerrainSubsystem.Terrain.GetCellValue(cell);

        public void PublishSectionContaining(Point3 cell) {
            Point3 section = VoxelChunk.GetChunkCoordinates(cell);
            m_column.ResidentSectionMask |= 1u << section.Y;
            TerrainSubsystem.NotifySectionReady(section);
        }

        public void Dispose() {
            NetworkManager.IsClientRunningFunc = m_previousClient;
            Behavior.Dispose();
            m_updater.Dispose();
            TerrainSubsystem.Terrain.Dispose();
            m_registry.Dispose();
        }
    }

    sealed class RecordingTerrain : SubsystemTerrain {
        public List<Point3> ChangedCells { get; } = [];
        public List<Point3> DestroyedCells { get; } = [];

        public override void ChangeCell(int x, int y, int z, long value, bool updateModificationCounter = true, MovingBlock movingBlock = null) {
            ChangedCells.Add(new Point3(x, y, z));
            Terrain.SetCellValueFast(x, y, z, value);
        }

        public override void DestroyCell(int toolLevel, int x, int y, int z, long newValue, bool noDrop, bool noParticleSystem,
            MovingBlock movingBlock = null) {
            DestroyedCells.Add(new Point3(x, y, z));
            Terrain.SetCellValueFast(x, y, z, newValue);
        }

        public override void ProcessModifiedCells() { }
    }

    sealed class OpenAir : AirBlock {
        public override bool IsFluidBlocker_(long value) => false;
    }

    sealed class Stone : CubeBlock {
        public override bool IsFluidBlocker_(long value) => true;
    }
}
