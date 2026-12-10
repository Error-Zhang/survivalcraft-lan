using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class PlantSectionReadinessTest {
    const int Ivy = 301;
    const int Cactus = 302;
    const int Soil = 303;
    const int Dirt = 304;
    const int Sand = 305;
    const int Water = 306;

    [Theory]
    [InlineData(15, true)]
    [InlineData(16, false)]
    public void IvyWaitsForItsUpperOrSideSupport(int y, bool upperMissing) {
        using Fixture fixture = new();
        Point3 ivy = new(15, y, 4);
        TerrainColumn neighbor = fixture.Terrain.AllocateColumn(1, 0);
        neighbor.UsesLocalSectionStreaming = true;
        neighbor.ResidentSectionMask = upperMissing ? 1u : 0u;
        long ivyValue = Terrain.MakeBlockValue(Ivy, 0, IvyBlock.SetFace(0, 1));
        fixture.Terrain.SetCellValueFast(ivy, ivyValue);
        fixture.Column.ResidentSectionMask = upperMissing ? 1u : 2u;

        fixture.Ivy.OnNeighborBlockChanged(ivy.X, ivy.Y, ivy.Z, ivy.X, ivy.Y, ivy.Z);
        Assert.Empty(fixture.Mutations);

        fixture.Column.ResidentSectionMask = 3;
        neighbor.ResidentSectionMask = 3;
        fixture.Ivy.OnNeighborBlockChanged(ivy.X, ivy.Y, ivy.Z, ivy.X, ivy.Y, ivy.Z);
        Assert.Equal(ivy, Assert.Single(fixture.Mutations));
        Assert.Equal(BuiltInBlocks.Air, fixture.Terrain.GetCellContents(ivy));
    }

    [Fact]
    public void IvyPollAndPendingGrowthWaitForResidentTarget() {
        using Fixture fixture = new();
        int x = Enumerable.Range(1, 14).First(x => !IvyBlock.IsGrowthStopCell(x, 16, 4));
        Point3 source = new(x, 16, 4);
        Point3 target = source - Point3.UnitY;
        long ivy = Terrain.MakeBlockValue(Ivy);
        fixture.Terrain.SetCellValueFast(source, ivy);
        fixture.Column.ResidentSectionMask = 2;

        fixture.Ivy.m_random = SuccessfulRandom(0.5f);
        fixture.Ivy.OnPoll(ivy, source.X, source.Y, source.Z, 0);
        Assert.False(fixture.Ivy.HasQueuedUpdatesForTesting);

        fixture.Column.ResidentSectionMask = 3;
        fixture.Ivy.m_random = SuccessfulRandom(0.5f);
        fixture.Ivy.OnPoll(ivy, source.X, source.Y, source.Z, 1);
        Assert.True(fixture.Ivy.HasQueuedUpdateForTesting(target));

        fixture.Column.ResidentSectionMask = 2;
        fixture.At(60);
        fixture.Ivy.Update(0);
        Assert.Empty(fixture.Mutations);
        Assert.True(fixture.Ivy.HasQueuedUpdateForTesting(target));

        fixture.Column.ResidentSectionMask = 3;
        fixture.At(120);
        fixture.Ivy.Update(0);
        Assert.Equal(target, Assert.Single(fixture.Mutations));
        Assert.False(fixture.Ivy.HasQueuedUpdatesForTesting);
    }

    [Fact]
    public void CactusSupportDoesNotTreatAParkedCellAsAir() {
        using Fixture fixture = new();
        Point3 cactus = new(4, 16, 4);
        fixture.Terrain.SetCellValueFast(cactus, Terrain.MakeBlockValue(Cactus));
        fixture.Column.ResidentSectionMask = 2;

        fixture.Cactus.OnNeighborBlockChanged(4, 16, 4, 4, 17, 4);
        Assert.Empty(fixture.Mutations);

        fixture.Column.ResidentSectionMask = 3;
        fixture.Terrain.SetCellValueFast(cactus - Point3.UnitY, Terrain.MakeBlockValue(Sand));
        fixture.Cactus.OnNeighborBlockChanged(4, 16, 4, 4, 15, 4);
        Assert.Empty(fixture.Mutations);

        fixture.Terrain.SetCellValueFast(cactus - Point3.UnitY, 0);
        fixture.Cactus.OnNeighborBlockChanged(4, 16, 4, 4, 15, 4);
        Assert.Equal(cactus, Assert.Single(fixture.Mutations));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CactusPendingGrowthRechecksSupportWhenTheTargetReturns(bool keepSupport) {
        using Fixture fixture = new();
        Point3 cactus = new(4, 15, 4);
        Point3 below = cactus - Point3.UnitY;
        Point3 target = cactus + Point3.UnitY;
        long cactusValue = Terrain.MakeBlockValue(Cactus);
        fixture.Terrain.SetCellValueFast(cactus, cactusValue);
        fixture.Terrain.SetCellValueFast(below, Terrain.MakeBlockValue(Sand));
        fixture.Terrain.SetCellValueFast(target, Terrain.MakeBlockValue(BuiltInBlocks.Air, 15, 0));
        fixture.Column.ResidentSectionMask = 3;
        fixture.Cactus.m_random = SuccessfulRandom(0.25f);
        fixture.Cactus.OnPoll(cactusValue, cactus.X, cactus.Y, cactus.Z, 0);

        fixture.Column.ResidentSectionMask = 1;
        fixture.At(20);
        fixture.Cactus.Update(0);
        Assert.Empty(fixture.Mutations);

        fixture.Column.ResidentSectionMask = 3;
        if (!keepSupport) {
            fixture.Terrain.SetCellValueFast(below, 0);
        }
        fixture.At(40);
        fixture.Cactus.Update(0);

        if (keepSupport) {
            Assert.Equal(target, Assert.Single(fixture.Mutations));
            Assert.Equal(Cactus, fixture.Terrain.GetCellContents(target));
        }
        else {
            Assert.Empty(fixture.Mutations);
            Assert.Equal(BuiltInBlocks.Air, fixture.Terrain.GetCellContents(target));
        }
    }

    [Fact]
    public void SoilDryingWaitsForUnknownPathsAndIsRecheckedBeforeWriting() {
        using Fixture fixture = new();
        Point3 soil = new(4, 15, 4);
        long hydrated = Terrain.MakeBlockValue(Soil, 0, SoilBlock.SetHydration(0, true));
        fixture.Terrain.SetCellValueFast(soil, hydrated);
        fixture.Column.ResidentSectionMask = 1;

        fixture.Soil.OnPoll(hydrated, 4, 15, 4, 0);
        Assert.False(fixture.Soil.TryGetQueuedHydrationForTesting(soil, out _));

        fixture.Column.ResidentSectionMask = 3;
        fixture.Soil.OnPoll(hydrated, 4, 15, 4, 1);
        Assert.True(fixture.Soil.TryGetQueuedHydrationForTesting(soil, out bool expectedHydration));
        Assert.False(expectedHydration);

        fixture.Column.ResidentSectionMask = 1;
        fixture.At(10);
        fixture.Soil.Update(0);
        Assert.Empty(fixture.Mutations);
        Assert.True(fixture.Soil.TryGetQueuedHydrationForTesting(soil, out _));

        fixture.Terrain.SetCellValueFast(soil + Point3.UnitY, Terrain.MakeBlockValue(Water));
        fixture.Column.ResidentSectionMask = 3;
        fixture.At(20);
        fixture.Soil.Update(0);
        Assert.Empty(fixture.Mutations);
        Assert.False(fixture.Soil.TryGetQueuedHydrationForTesting(soil, out _));

        fixture.Terrain.SetCellValueFast(soil + Point3.UnitY, 0);
        fixture.Soil.OnPoll(hydrated, 4, 15, 4, 2);
        fixture.At(30);
        fixture.Soil.Update(0);
        Assert.Equal(soil, Assert.Single(fixture.Mutations));
        Assert.False(SoilBlock.GetHydration(Terrain.ExtractData(fixture.Terrain.GetCellValue(soil))));
    }

    [Fact]
    public void ResidentWaterStillHydratesSoilWhenAnotherPathIsMissing() {
        using Fixture fixture = new();
        Point3 soil = new(4, 15, 4);
        long dry = Terrain.MakeBlockValue(Soil);
        fixture.Terrain.SetCellValueFast(soil, dry);
        fixture.Terrain.SetCellValueFast(soil + Point3.UnitX, Terrain.MakeBlockValue(Water));
        fixture.Column.ResidentSectionMask = 1;

        fixture.Soil.OnPoll(dry, 4, 15, 4, 0);
        fixture.At(10);
        fixture.Soil.Update(0);

        Assert.Equal(soil, Assert.Single(fixture.Mutations));
        Assert.True(SoilBlock.GetHydration(Terrain.ExtractData(fixture.Terrain.GetCellValue(soil))));
    }

    [Fact]
    public void TrampledSoilKeepsItsPendingChangeUntilTheCellIsResident() {
        using Fixture fixture = new();
        Point3 soil = new(4, 16, 4);
        fixture.Terrain.SetCellValueFast(soil, Terrain.MakeBlockValue(Soil));
        fixture.Column.ResidentSectionMask = 1;
        fixture.Soil.QueueDegradeForTesting(soil);

        fixture.At(2.5);
        fixture.Soil.Update(0);
        Assert.Empty(fixture.Mutations);
        Assert.True(fixture.Soil.HasQueuedDegradeForTesting(soil));

        fixture.Column.ResidentSectionMask = 3;
        fixture.At(5);
        fixture.Soil.Update(0);
        Assert.Equal(soil, Assert.Single(fixture.Mutations));
        Assert.Equal(Dirt, fixture.Terrain.GetCellContents(soil));
    }

    static Game.Random SuccessfulRandom(float threshold) {
        for (int seed = 0; ; seed++) {
            if (new Game.Random(seed).Float() < threshold) {
                return new Game.Random(seed);
            }
        }
    }

    sealed class Fixture : IDisposable {
        readonly TestTerrain m_subsystemTerrain;
        readonly SubsystemTime m_time = new() { m_gameTimeDelta = 0.1f };

        public Fixture() {
            BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
            BlockRegistrySnapshot registry = new(
                empty.Blocks.SetItem(0, new TestAirBlock()).SetItem(Dirt, new CubeBlock()),
                empty.FluidBlocks, FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty,
                empty.BlockTypeToOriginalIndex, FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes,
                new BuiltInBlocks.Indices(new MaterialIds {
                    ["ivy"] = IvyId, ["soil"] = SoilId, ["dirt"] = Dirt, ["water"] = Water
                }));
            BlockRegistryFixture.TestProject project = new(registry);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            m_subsystemTerrain = new TestTerrain { Terrain = Terrain, m_project = project };
            m_subsystemTerrain.BindDependencies();
            m_subsystemTerrain.TerrainUpdater = new TerrainUpdater(m_subsystemTerrain);
            Column = Terrain.AllocateColumn(0, 0);
            Column.UsesLocalSectionStreaming = true;
            Ivy = new SubsystemIvyBlockBehavior { SubsystemTerrain = m_subsystemTerrain, m_project = project, m_subsystemTime = m_time };
            WorldSettings worldSettings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
            worldSettings.EnvironmentRules.EnvironmentBehaviorMode = EnvironmentBehaviorMode.Living;
            Cactus = new SubsystemCactusBlockBehavior {
                SubsystemTerrain = m_subsystemTerrain, m_cactusBlockIndex = CactusId, m_sandBlockIndex = Sand, m_subsystemTime = m_time,
                m_subsystemGameInfo = new SubsystemGameInfo { WorldSettings = worldSettings }
            };
            Soil = new SubsystemSoilBlockBehavior { SubsystemTerrain = m_subsystemTerrain, m_project = project, m_subsystemTime = m_time };
        }

        const int IvyId = PlantSectionReadinessTest.Ivy;
        const int CactusId = PlantSectionReadinessTest.Cactus;
        const int SoilId = PlantSectionReadinessTest.Soil;

        public Terrain Terrain { get; } = new();
        public TerrainColumn Column { get; }
        public SubsystemIvyBlockBehavior Ivy { get; }
        public SubsystemCactusBlockBehavior Cactus { get; }
        public SubsystemSoilBlockBehavior Soil { get; }
        public List<Point3> Mutations => m_subsystemTerrain.Mutations;

        public void At(double time) => m_time.m_gameTime = time;

        public void Dispose() => m_subsystemTerrain.Dispose();
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }

    sealed class TestAirBlock : AirBlock {
        public override bool IsCollidable_(long value) => false;
    }

    sealed class TestTerrain : SubsystemTerrain {
        public List<Point3> Mutations { get; } = [];

        public override bool TryDestroyCell(int toolLevel, Point3 cell, long newValue, bool noDrop, bool noParticleSystem,
            MovingBlock movingBlock = null, long? expectedValue = null) => TryChangeCell(cell, newValue, expectedValue: expectedValue);

        public override bool TryChangeCell(Point3 cell, long value, bool updateModificationCounter = true, MovingBlock movingBlock = null,
            bool fromNetwork = false, long? expectedValue = null) {
            if (!TerrainUpdater.TryGetResidentCell(cell, out long current) || expectedValue.HasValue && current != expectedValue) {
                return false;
            }
            Mutations.Add(cell);
            Terrain.SetCellValueFast(cell, value);
            return true;
        }
    }
}
