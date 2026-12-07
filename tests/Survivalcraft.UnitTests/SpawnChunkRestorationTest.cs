using System.Runtime.CompilerServices;
using Engine;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class SpawnChunkRestorationTest {
    [Fact]
    public void PendingEntitiesWaitForTheirSectionAndPreviousInstanceToLeave() {
        using Fixture fixture = new();
        SpawnEntityData above = new() { EntityId = 1, Position = new Vector3(4, 81, 5) };
        SpawnEntityData stillActive = new() { EntityId = 2, Position = new Vector3(4, 17, 5) };
        SpawnEntityData ready = new() { EntityId = 3, Position = new Vector3(5, 20, 4) };
        SpawnChunk spawn = new() { SpawnsData = [above, stillActive, ready] };
        fixture.Project.AttachedId = stillActive.EntityId;

        fixture.Restore(spawn);

        Assert.Equal([ready.EntityId], fixture.Subsystem.AttemptedIds);
        Assert.Equal([above, stillActive], spawn.SpawnsData);

        fixture.Project.AttachedId = 0;
        fixture.Column.ResidentSectionMask |= 1u << 5;
        fixture.Restore(spawn);

        Assert.Equal([ready.EntityId, above.EntityId, stillActive.EntityId], fixture.Subsystem.AttemptedIds);
        Assert.Empty(spawn.SpawnsData);
    }

    [Fact]
    public void RestoreRetriesFailuresWithoutRecreatingSuccessfulEntities() {
        using Fixture fixture = new();
        SpawnEntityData first = new() { EntityId = 1, Position = new Vector3(4, 18, 5) };
        SpawnEntityData second = new() { EntityId = 2, Position = new Vector3(5, 18, 4) };
        SpawnEntityData third = new() { EntityId = 3, Position = new Vector3(6, 18, 7) };
        SpawnChunk spawn = new() { SpawnsData = [first, second, third] };
        fixture.Subsystem.ThrowForId = second.EntityId;

        Assert.Throws<InvalidOperationException>(() => fixture.Restore(spawn));

        Assert.Equal([second, third], spawn.SpawnsData);
        fixture.Subsystem.ThrowForId = 0;
        fixture.Restore(spawn);

        Assert.Equal([first.EntityId, second.EntityId, second.EntityId, third.EntityId], fixture.Subsystem.AttemptedIds);
        Assert.Empty(spawn.SpawnsData);
    }

    sealed class RestoreProject : Project {
        public int AttachedId { get; set; }

        public override Entity FindEntity(int entityID) => entityID == AttachedId ? new Entity() : null;
    }

    sealed class RecordingSpawn : SubsystemSpawn {
        public List<int> AttemptedIds { get; } = [];
        public int ThrowForId { get; set; }

        public override Entity SpawnEntity(SpawnEntityData data) {
            AttemptedIds.Add(data.EntityId);
            if (data.EntityId == ThrowForId) {
                throw new InvalidOperationException();
            }
            return new Entity();
        }
    }

    sealed class Fixture : IDisposable {
        readonly Terrain m_terrain = new();
        readonly TerrainUpdater m_updater;

        public Fixture() {
            BlockRegistryFixture.TestProject terrainProject = new(BlockRegistrySnapshot.Empty);
            terrainProject.RegisterSubsystem(new SubsystemGameInfo());
            terrainProject.RegisterSubsystem(new SubsystemSky());
            terrainProject.RegisterSubsystem(new SubsystemSeasons());
            terrainProject.RegisterSubsystem(new SubsystemBlockBehaviors());
            terrainProject.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            m_updater = new TerrainUpdater(new SubsystemTerrain { m_project = terrainProject, Terrain = m_terrain });
            Column = m_terrain.AllocateColumn(0, 0);
            Column.ThreadState = TerrainColumnState.Valid;
            Column.UsesLocalSectionStreaming = true;
            Column.ResidentSectionMask = 1u << 1;
            Subsystem = new RecordingSpawn { m_project = Project };
        }

        public RestoreProject Project { get; } = new();
        public TerrainColumn Column { get; }
        public RecordingSpawn Subsystem { get; }

        public void Restore(SpawnChunk chunk) => Subsystem.RestoreSpawnChunk(chunk, m_updater);

        public void Dispose() {
            m_updater.Dispose();
            m_terrain.Dispose();
        }
    }
}
