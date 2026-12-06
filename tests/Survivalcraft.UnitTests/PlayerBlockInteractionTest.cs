using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class PlayerBlockInteractionTest {
    [Fact]
    public void PlacingThrottlesOnlyTheNextInteraction() {
        InteractionPlayer player = new() {
            m_subsystemTime = new SubsystemTime { m_gameTime = 12 },
            m_lastActionTime = 10,
            CanPlace = true
        };

        Assert.True(player.CanInteractNow(0.33));
        Assert.True(player.ExecutePlayerInteraction(0, 1, 0, default, null, null, out ComponentPlayer.InteractAction action));
        Assert.Equal(ComponentPlayer.InteractAction.Place, action);
        Assert.False(player.CanInteractNow(0.33));
        Assert.True(player.m_subsystemTime.GameTime - player.m_lastActionTime > 0.33);

        player.m_subsystemTime.m_gameTime = 12.32;
        Assert.False(player.CanInteractNow(0.33));
        player.m_subsystemTime.m_gameTime = 12.34;
        Assert.True(player.CanInteractNow(0.33));
    }

    [Fact]
    public void FailedInteractionCanBeRetriedImmediately() {
        InteractionPlayer player = new() { m_subsystemTime = new SubsystemTime { m_gameTime = 12 } };

        Assert.False(player.ExecutePlayerInteraction(0, 1, 0, default, null, null, out _));
        Assert.True(player.CanInteractNow(0.33));
    }

    [Theory]
    [InlineData(VoxelValue.MaximumBlockId, VoxelValue.MaximumData, true)]
    [InlineData(VoxelValue.MaximumBlockId, VoxelValue.MaximumData - 1, false)]
    [InlineData(VoxelValue.MaximumBlockId - 1, VoxelValue.MaximumData, false)]
    public void DeferredTerrainInteractionChecksBlockStateSeparatelyFromLighting(int blockId, int state, bool canInteract) {
        const int originalBlockId = VoxelValue.MaximumBlockId;
        CellFace face = new(1, 1, 1, 3);
        long originalValue = Terrain.MakeBlockValue(originalBlockId, 2, VoxelValue.MaximumData);
        long currentValue = Terrain.MakeBlockValue(blockId, 13, state);
        using Terrain terrain = new();
        terrain.AllocateColumn(0, 0);
        terrain.SetCellValueFast(face.Point, originalValue);

        RecordingBlockBehavior behavior = new();
        SubsystemBlockBehavior[][] behaviors = new SubsystemBlockBehavior[originalBlockId + 1][];
        behaviors[originalBlockId] = [behavior];
        ComponentMiner miner = new() {
            ComponentCreature = new ComponentCreature(),
            m_subsystemTerrain = new SubsystemTerrain { Terrain = terrain },
            m_subsystemBlockBehaviors = new SubsystemBlockBehaviors { m_blockBehaviorsByContents = behaviors }
        };
        miner.SetRequiresPending(ComponentMiner.PendingAction.Interact);

        Assert.False(miner.Interact(new TerrainRaycastResult { CellFace = face, Value = originalValue }));
        Assert.True(miner.IsPending(ComponentMiner.PendingAction.Interact));
        terrain.SetCellValueFast(face.Point, currentValue);

        Assert.Equal(canInteract, miner.ExecuteInteract(ComponentMiner.TargetMode.Pending));
        Assert.False(miner.IsPending(ComponentMiner.PendingAction.Interact));
        if (canInteract) {
            Assert.NotNull(behavior.Hit);
            Assert.Equal(currentValue, behavior.Hit.Value.Value);
            Assert.Equal(face, behavior.Hit.Value.CellFace);
        }
        else {
            Assert.Null(behavior.Hit);
        }
    }

    sealed class RecordingBlockBehavior : SubsystemBlockBehavior {
        public TerrainRaycastResult? Hit { get; private set; }

        public override bool OnInteract(TerrainRaycastResult raycastResult, ComponentMiner componentMiner) {
            Hit = raycastResult;
            return true;
        }
    }

    sealed class InteractionPlayer : ComponentPlayer {
        public bool CanPlace { get; set; }

        public override void DealWithPlayerInteract(int priorityUse, int priorityPlace, int priorityInteract, PlayerInput playerInput,
            TerrainRaycastResult? terrainRaycastResult, MovingBlocksRaycastResult? movingBlocksRaycastResult, out bool flag,
            out InteractAction action) {
            flag = CanPlace;
            action = flag ? InteractAction.Place : InteractAction.None;
        }
    }
}
