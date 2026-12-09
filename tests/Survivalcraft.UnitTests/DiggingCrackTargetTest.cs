using System.Reflection;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Graphics;
using Engine.Voxels;
using Game;
using Game.Gameplay;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class DiggingCrackTargetTest {
    const int TestBlockId = VoxelValue.MaximumBlockId;
    static readonly CellFace s_target = new(3, TerrainColumn.SliceHeight, 4, 5);
    static readonly long s_original = Terrain.MakeBlockValue(TestBlockId, 1, VoxelValue.MaximumData);

    [Fact]
    public void DigTargetSurvivesLightChangesButRejectsUnloadedAndReplacedCells() {
        using Fixture fixture = new();
        fixture.StartDigging();
        Assert.Equal(s_target, fixture.Miner.DigCellFace);

        long relit = Terrain.ReplaceLight(s_original, 13);
        fixture.SetCellValue(relit);
        Assert.True(fixture.Miner.TryReadCurrentDigTarget(s_target, out long current));
        Assert.Equal(relit, current);

        fixture.Column.ResidentSectionMask = 1u;
        Assert.False(fixture.Miner.TryReadCurrentDigTarget(s_target, out _));
        fixture.Column.ResidentSectionMask = 3u;
        Assert.True(fixture.Miner.TryReadCurrentDigTarget(s_target, out _));

        fixture.SetCellValue(Terrain.MakeBlockValue(TestBlockId - 1, 13, VoxelValue.MaximumData));
        Assert.False(fixture.Miner.TryReadCurrentDigTarget(s_target, out _));
        fixture.SetCellValue(Terrain.MakeBlockValue(TestBlockId, 13, VoxelValue.MaximumData - 1));
        Assert.False(fixture.Miner.TryReadCurrentDigTarget(s_target, out _));
    }

    [Fact]
    public void MeshBuildDiscardsChangesDuringTheBlockCallbackAndKeepsPriorCache() {
        using Fixture fixture = new();
        fixture.StartDigging();
        using ComponentDiggingCracks cracks = new() { m_componentMiner = fixture.Miner, m_subsystemTerrain = fixture.Subsystem };
        Texture2D texture = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));

        Assert.True(cracks.PrepareCrackMesh(s_target, s_original, texture, fixture.Block));
        Assert.Equal(1, fixture.Block.MeshBuilds);

        long relit = Terrain.ReplaceLight(s_original, 7);
        fixture.SetCellValue(relit);
        fixture.Block.OnBuild = () => fixture.SetCellValue(Terrain.ReplaceLight(s_original, 8));
        Assert.False(cracks.PrepareCrackMesh(s_target, relit, texture, fixture.Block));
        Assert.Equal(2, fixture.Block.MeshBuilds);

        fixture.Block.OnBuild = null;
        fixture.SetCellValue(s_original);
        Assert.True(cracks.PrepareCrackMesh(s_target, s_original, texture, fixture.Block));
        Assert.Equal(2, fixture.Block.MeshBuilds);

        fixture.SetCellValue(relit);
        Assert.True(cracks.PrepareCrackMesh(s_target, relit, texture, fixture.Block));
        Assert.Equal(3, fixture.Block.MeshBuilds);
    }

    sealed class Fixture : IDisposable {
        readonly BlockRegistryFixture m_registry;
        readonly Terrain m_world = new();
        readonly Func<bool> m_previousClient = NetworkManager.IsClientRunningFunc;
        public RecordingBlock Block { get; } = new();
        public ComponentMiner Miner { get; }
        public SubsystemTerrain Subsystem { get; }
        public TerrainColumn Column { get; }

        public Fixture() {
            m_registry = BlockRegistryFixture.Install((BuiltInBlocks.Air, new AirBlock()), (TestBlockId, Block));
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
            settings.Rules.GameMode = GameMode.Survival;
            SubsystemGameInfo gameInfo = new() { WorldSettings = settings };
            project.RegisterSubsystem(gameInfo);
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            Subsystem = new SubsystemTerrain { m_project = project, Terrain = m_world };
            Subsystem.TerrainUpdater = new TerrainUpdater(Subsystem);
            Miner = new FixedDigTimeMiner {
                m_subsystemTerrain = Subsystem,
                m_subsystemGameInfo = gameInfo,
                m_subsystemTime = new SubsystemTime()
            };
            typeof(ComponentMiner).GetProperty(nameof(ComponentMiner.RuntimeServices), BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(Miner, GameRuntimeServices.ForProject(project));
            Column = m_world.AllocateColumn(0, 0);
            Column.UsesLocalSectionStreaming = true;
            Column.ResidentSectionMask = 3u;
            NetworkManager.IsClientRunningFunc = static () => false;
        }

        public void StartDigging() {
            SetCellValue(s_original);
            Assert.False(Miner.Dig(new TerrainRaycastResult { CellFace = s_target, Value = s_original }));
        }

        public void SetCellValue(long value) => m_world.SetCellValueFast(s_target.Point, value);

        public void Dispose() {
            NetworkManager.IsClientRunningFunc = m_previousClient;
            Subsystem.TerrainUpdater.Dispose();
            m_world.Dispose();
            m_registry.Dispose();
        }
    }

    sealed class FixedDigTimeMiner : ComponentMiner {
        public override float CalculateDigTime(long digValue, long toolValue) => 4f;
        public override bool IsLevelSufficientForTool(long toolValue) => true;
    }

    sealed class RecordingBlock : CubeBlock {
        public int MeshBuilds { get; private set; }
        public Action OnBuild { get; set; }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            MeshBuilds++;
            OnBuild?.Invoke();
        }
    }
}
