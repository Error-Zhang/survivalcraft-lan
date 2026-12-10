using Engine;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class CreatureAreaCountTest {
    [Theory]
    [InlineData(4f, 4f)]
    [InlineData(4f, 20f)]
    public void LiveCreatureAndSleepingRecordCountOnceWhenBothAreInside(float liveX, float sleepingX) {
        using Fixture fixture = new();
        ComponentBody body = fixture.AddDespawningCreature(7, liveX);
        fixture.AddSleepingRecord(body.Entity.Id, sleepingX);

        Assert.Equal(1, fixture.Count());
        Assert.Equal(1, fixture.Creatures.CountCreatures(false));
    }

    [Fact]
    public void SleepingRecordStillCountsAfterTheLiveBodyLeavesTheRegion() {
        using Fixture fixture = new();
        ComponentBody body = fixture.AddDespawningCreature(7, 4f);
        fixture.AddSleepingRecord(body.Entity.Id, 4f);

        body.Position = new Vector3(33f, 48f, 8f);

        Assert.Equal(1, fixture.Count());
        Assert.Equal(1, fixture.Creatures.CountCreaturesInArea(new Vector2(33f, 8f), new Vector2(33f, 8f), false));
    }

    [Fact]
    public void DespawningCreaturesAndRecordsWithoutPositiveIdsCountIndividually() {
        using Fixture fixture = new();
        fixture.AddDespawningCreature(7, 4f);
        fixture.AddSleepingRecord(0, 5f);
        fixture.AddSleepingRecord(0, 6f);
        fixture.AddSleepingRecord(-1, 7f);
        fixture.AddSleepingRecord(-1, 8f);

        Assert.Equal(5, fixture.Count());
    }

    [Fact]
    public void OverlapOnlySuppressesRecordsWithAMatchingSpawnCategory() {
        using Fixture fixture = new();
        ComponentBody body = fixture.AddDespawningCreature(7, 4f, constantSpawn: true);
        fixture.AddSleepingRecord(body.Entity.Id, 4f);
        fixture.AddSleepingRecord(body.Entity.Id, 5f, constantSpawn: true);

        Assert.Equal(1, fixture.Count());
        Assert.Equal(1, fixture.Count(constantSpawn: true));
    }

    [Fact]
    public void AttachedEntityWithoutAnIndexedBodyDoesNotSuppressTheSleepingRecord() {
        using Fixture fixture = new();
        ComponentBody body = fixture.AddDespawningCreature(7, 4f);
        fixture.Bodies.RemoveBody(body);
        fixture.AddSleepingRecord(body.Entity.Id, 4f);

        Assert.Equal(1, fixture.Count());
    }

    sealed class Fixture : IDisposable {
        readonly Project m_project = new() { PostponeFireEntityAddedEvents = false };
        readonly SubsystemSpawn m_spawn = new();

        public Fixture() {
            Creatures = new SubsystemCreatureSpawn { m_subsystemBodies = Bodies, m_subsystemSpawn = m_spawn };
            m_project.RegisterSubsystem(Bodies);
            m_project.RegisterSubsystem(m_spawn);
            m_project.RegisterSubsystem(Creatures);
        }

        public SubsystemBodies Bodies { get; } = new();
        public SubsystemCreatureSpawn Creatures { get; }

        public ComponentBody AddDespawningCreature(int id, float x, bool constantSpawn = false) {
            Entity entity = new() { m_project = m_project, Id = id };
            ComponentBody body = new() { m_entity = entity, Position = new Vector3(x, 48f, 8f) };
            ComponentCreature creature = new() { m_entity = entity, ComponentBody = body, ConstantSpawn = constantSpawn };
            ComponentSpawn spawn = new() { m_entity = entity, ComponentFrame = body, ComponentCreature = creature, DespawnTime = 1d };
            entity.SetComponentsForTesting([body, creature, spawn]);
            m_project.AddEntity(entity);
            return body;
        }

        public void AddSleepingRecord(int id, float x, bool constantSpawn = false) {
            Vector3 position = new(x, 48f, 8f);
            m_spawn.GetOrCreateSpawnChunk(Terrain.ToChunk(position.XZ)).SpawnsData.Add(
                new SpawnEntityData { EntityId = id, Position = position, ConstantSpawn = constantSpawn });
        }

        public int Count(bool constantSpawn = false) => Creatures.CountCreaturesInArea(Vector2.Zero, new Vector2(32f), constantSpawn);

        public void Dispose() => m_project.Dispose();
    }
}
