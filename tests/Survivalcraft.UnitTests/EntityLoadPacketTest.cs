using Engine;
using Game;
using Game.Network;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class EntityLoadPacketTest {
    static readonly Point3 s_position = new(4, 9, 21);

    [Theory]
    [InlineData(512)]
    [InlineData(768)]
    public void PacketReplacementKeepsEntityAndBlockPositionIndexesConsistent(int receivedId) {
        using PacketWorld world = new();
        ProbeBlockEntity oldBlock = world.AddExistingBlock(512);

        world.ApplyPacket(world.CreateBlockRecord(receivedId, s_position));

        Entity replacement = Assert.Single(world.Project.Entities);
        Assert.Equal(receivedId, replacement.Id);
        Assert.Same(replacement, world.Project.FindEntity(receivedId));
        Assert.Same(replacement, world.Blocks.GetBlockEntity(s_position).Entity);
        Assert.NotSame(oldBlock.Entity, replacement);
        Assert.Equal(1, oldBlock.DisposeCount);
        world.Blocks.OnEntityRemoved(oldBlock.Entity);
        Assert.Same(replacement, world.Blocks.GetBlockEntity(s_position).Entity);
        if (receivedId != 512) {
            Assert.Null(world.Project.FindEntity(512));
        }
    }

    [Fact]
    public void FailedPacketLoadLeavesThePreviousBlockAndItsIndexesIntact() {
        using PacketWorld world = new();
        ProbeBlockEntity oldBlock = world.AddExistingBlock(512);
        int nextId = world.Project.NextEntityID;

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => world.ApplyPacket(
            world.CreateBlockRecord(512, s_position),
            world.CreateBlockRecord(768, s_position + new Point3(1, 0, 0), throwOnLoad: true)));

        Assert.Contains("测试方块实体无法加载", error.GetBaseException().Message);
        Assert.Same(oldBlock.Entity, Assert.Single(world.Project.Entities));
        Assert.Same(oldBlock.Entity, world.Project.FindEntity(512));
        Assert.Same(oldBlock, world.Blocks.GetBlockEntity(s_position));
        Assert.Equal(nextId, world.Project.NextEntityID);
        Assert.Equal(0, oldBlock.DisposeCount);
    }

    [Fact]
    public void ClosingFromAnEntityReplacementCallbackKeepsTheCurrentWorld() {
        using PacketWorld world = new();
        ProbeBlockEntity oldBlock = world.AddExistingBlock(512);
        world.Project.BeforeEntityAdded += (_, _) => GameManager.DisposeProject();

        Assert.Throws<InvalidOperationException>(() => world.ApplyPacket(world.CreateBlockRecord(512, s_position)));

        Assert.Same(world.Project, GameManager.Project);
        Assert.Same(oldBlock.Entity, world.Project.FindEntity(512));
        Assert.Equal(0, oldBlock.DisposeCount);
    }

    sealed class PacketWorld : IDisposable {
        const string TemplateName = "PacketBlockEntity";
        const string ComponentClass = "Test.PacketBlockEntity";
        readonly Project m_previousProject = GameManager.Project;
        readonly DatabaseObject m_template;

        public Project Project { get; }
        public SubsystemBlockEntities Blocks { get; } = new();

        public PacketWorld() {
            GameDatabase database = new(YamlGameDatabaseTest.BuildBuiltInDatabase(), new Dictionary<string, TemplateTypeBinding> {
                [ComponentClass] = new(typeof(ProbeBlockEntity), static () => new ProbeBlockEntity())
            });
            DatabaseObject root = database.Database.Root;
            m_template = new DatabaseObject(database.EntityTemplateType, TemplateName) { NestingParent = root };
            DatabaseObject member = new(database.MemberComponentTemplateType, "Block") { NestingParent = m_template };
            member.SetNestedValue("Class", ComponentClass);
            member.SetNestedValue("IsOptional", false);
            member.SetNestedValue("LoadOrder", 0);
            DatabaseObject projectTemplate = new(database.ProjectTemplateType, "PacketTestWorld") { NestingParent = root };
            Project = new Project(database, new ProjectData(database, projectTemplate, null));
            Project.RegisterSubsystem(Blocks);
            GameManager.m_project = Project;
        }

        public ProbeBlockEntity AddExistingBlock(int id) {
            Entity entity = Project.CreateEntity(CreateBlockRecord(id, s_position).ValuesDictionary, id);
            Project.AddEntity(entity);
            return entity.FindComponent<ProbeBlockEntity>(true);
        }

        public EntityData CreateBlockRecord(int id, Point3 position, bool throwOnLoad = false) {
            ValuesDictionary template = Project.GameDatabase.CreateEntityTemplateValues(m_template);
            ValuesDictionary block = template.GetValue<ValuesDictionary>("Block");
            block.SetValue("Coordinates", position);
            block.SetValue("ThrowOnLoad", throwOnLoad);
            return new EntityData { Id = id, ValuesDictionary = template };
        }

        public void ApplyPacket(params EntityData[] records) {
            EntityLoadPacket packet = new() { entityDataList = new EntityDataList { EntitiesData = [..records] } };
            using PacketStreamWriter writer = new();
            packet.Serialize(new PacketSerializer(writer));
            using PacketStreamReader reader = new(writer.Data());
            EntityLoadPacket decoded = new();
            decoded.Serialize(new PacketSerializer(reader));
            decoded.Handle(isServer: false);
        }

        public void Dispose() {
            GameManager.m_project = m_previousProject;
            Project.Dispose();
        }
    }

    sealed class ProbeBlockEntity : ComponentBlockEntity {
        public int DisposeCount { get; private set; }

        public override void Load(ValuesDictionary valuesDictionary) {
            Coordinates = valuesDictionary.GetValue<Point3>("Coordinates");
            if (valuesDictionary.GetValue("ThrowOnLoad", false)) {
                throw new InvalidOperationException("测试方块实体无法加载。");
            }
        }

        public override void Dispose() => DisposeCount++;
    }
}
