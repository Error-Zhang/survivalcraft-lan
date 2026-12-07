using Engine;
using Game;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class BodyParentRestorationTest {
    [Fact]
    public void DetachedLoadKeepsReferenceForSaveAndBindsOnlyOnAddition() {
        using Fixture fixture = new();
        ComponentBody parent = fixture.AddBody(7);
        EntityData childData = fixture.CreateBody(8, parentId: 7);
        Entity child = fixture.Project.CreateEntity(childData.ValuesDictionary, childData.Id);
        ComponentBody childBody = child.FindComponent<ComponentBody>(true);

        Assert.Null(childBody.ParentBody);
        Assert.Empty(parent.ChildBodies);
        ValuesDictionary saved = new();
        childBody.Save(saved);
        Assert.Equal("id:7:Body", saved.GetValue<EntityReference>("ParentBody").ReferenceString);

        fixture.Project.AddEntity(child);

        Assert.Same(parent, childBody.ParentBody);
        Assert.Same(childBody, Assert.Single(parent.ChildBodies));
        fixture.Project.RemoveEntity(child, disposeEntity: true);
        Assert.Empty(parent.ChildBodies);
    }

    [Fact]
    public void FailedReplacementLeavesTheActiveParentAndChildRelationshipIntact() {
        using Fixture fixture = new();
        ComponentBody parent = fixture.AddBody(7);
        ComponentBody child = fixture.AddBody(8, parentId: 7);
        EntityData good = fixture.CreateBody(8, parentId: 7);
        EntityData broken = fixture.CreateBody(19, parentId: 7);
        broken.ValuesDictionary.GetValue<ValuesDictionary>("Body").Remove("ParentBodyRotationOffset");

        Assert.Throws<InvalidOperationException>(() => fixture.Project.ReplaceEntities(new EntityDataList { EntitiesData = [good, broken] }));

        Assert.Same(parent.Entity, fixture.Project.FindEntity(7));
        Assert.Same(child.Entity, fixture.Project.FindEntity(8));
        Assert.Null(fixture.Project.FindEntity(19));
        Assert.Same(parent, child.ParentBody);
        Assert.Same(child, Assert.Single(parent.ChildBodies));
    }

    [Fact]
    public void ReplacementChildFindsTheNewParentEvenWhenItAppearsFirstInTheBatch() {
        using Fixture fixture = new();
        ComponentBody oldParent = fixture.AddBody(7);
        ComponentBody oldChild = fixture.AddBody(8, parentId: 7);
        EntityData child = fixture.CreateBody(8, parentId: 7);
        EntityData parent = fixture.CreateBody(7);

        fixture.Project.ReplaceEntities(new EntityDataList { EntitiesData = [child, parent] });

        ComponentBody newParent = fixture.Project.FindEntity(7).FindComponent<ComponentBody>(true);
        ComponentBody newChild = fixture.Project.FindEntity(8).FindComponent<ComponentBody>(true);
        Assert.NotSame(oldParent, newParent);
        Assert.NotSame(oldChild, newChild);
        Assert.Same(newParent, newChild.ParentBody);
        Assert.Same(newChild, Assert.Single(newParent.ChildBodies));
        Assert.Empty(oldParent.ChildBodies);
        Assert.Null(oldChild.ParentBody);
    }

    [Fact]
    public void SavedCycleLeavesOneValidEdgeAndDoesNotInterruptTheReplacement() {
        using Fixture fixture = new();
        EntityData first = fixture.CreateBody(7, parentId: 8);
        EntityData second = fixture.CreateBody(8, parentId: 7);

        fixture.Project.ReplaceEntities(new EntityDataList { EntitiesData = [first, second] });

        ComponentBody firstBody = fixture.Project.FindEntity(7).FindComponent<ComponentBody>(true);
        ComponentBody secondBody = fixture.Project.FindEntity(8).FindComponent<ComponentBody>(true);
        Assert.Same(secondBody, firstBody.ParentBody);
        Assert.Null(secondBody.ParentBody);
        Assert.Same(firstBody, Assert.Single(secondBody.ChildBodies));
    }

    [Fact]
    public void ManualReparentingRejectsCyclesWithoutDetachingEitherBody() {
        ComponentBody root = new();
        ComponentBody branch = new() { ParentBody = root };
        ComponentBody leaf = new() { ParentBody = branch };

        Assert.Throws<InvalidOperationException>(() => root.ParentBody = leaf);
        Assert.Throws<InvalidOperationException>(() => branch.ParentBody = branch);

        Assert.Null(root.ParentBody);
        Assert.Same(branch, Assert.Single(root.ChildBodies));
        Assert.Same(leaf, Assert.Single(branch.ChildBodies));
        leaf.ParentBody = root;
        Assert.Empty(branch.ChildBodies);
        Assert.Contains(leaf, root.ChildBodies);
    }

    sealed class Fixture : IDisposable {
        const string BodyClass = "Test.ComponentBody";
        readonly GameDatabase m_database = new(YamlGameDatabaseTest.BuildBuiltInDatabase(), new Dictionary<string, TemplateTypeBinding> {
            [BodyClass] = new(typeof(ComponentBody), () => new ComponentBody())
        });
        readonly DatabaseObject m_entityTemplate;
        readonly DatabaseObject m_bodyTemplate;
        public Project Project { get; }

        public Fixture() {
            Project = new Project { m_gameDatabase = m_database, PostponeFireEntityAddedEvents = false };
            m_entityTemplate = new DatabaseObject(m_database.EntityTemplateType, "TestBodyEntity");
            m_bodyTemplate = new DatabaseObject(m_database.MemberComponentTemplateType, "Body");
            Project.RegisterSubsystem(new SubsystemTime());
            Project.RegisterSubsystem(new SubsystemTerrain());
            Project.RegisterSubsystem(new SubsystemBodies());
            Project.RegisterSubsystem(new SubsystemMovingBlocks());
            Project.RegisterSubsystem(new SubsystemAudio());
            Project.RegisterSubsystem(new SubsystemParticles());
            Project.RegisterSubsystem(new SubsystemBlockBehaviors());
            Project.RegisterSubsystem(new SubsystemWaterBlockBehavior());
            Project.RegisterSubsystem(new SubsystemPlayers());
        }

        public ComponentBody AddBody(int id, int parentId = 0) {
            EntityData data = CreateBody(id, parentId);
            Entity entity = Project.CreateEntity(data.ValuesDictionary, data.Id);
            Project.AddEntity(entity);
            return entity.FindComponent<ComponentBody>(true);
        }

        public EntityData CreateBody(int id, int parentId = 0) {
            ValuesDictionary body = new() {
                { "Class", BodyClass },
                { "IsOptional", false },
                { "LoadOrder", 0 },
                { "Position", Vector3.Zero },
                { "Rotation", Quaternion.Identity },
                { "BoxSize", Vector3.One },
                { "Mass", 1f },
                { "Density", 1f },
                { "AirDrag", Vector2.Zero },
                { "WaterDrag", Vector2.Zero },
                { "WaterSwayAngle", 0f },
                { "WaterTurnSpeed", 0f },
                { "CanEmbedInIce", false },
                { "Velocity", Vector3.Zero },
                { "MaxSmoothRiseHeight", 0f },
                { "ParentBody", parentId == 0 ? EntityReference.Null : EntityReference.FromReferenceString($"id:{parentId}:Body") },
                { "ParentBodyPositionOffset", Vector3.Zero },
                { "ParentBodyRotationOffset", Quaternion.Identity }
            };
            body.DatabaseObject = m_bodyTemplate;
            ValuesDictionary values = new() { DatabaseObject = m_entityTemplate };
            values.SetValue("Body", body);
            return new EntityData { Id = id, ValuesDictionary = values };
        }

        public void Dispose() => Project.Dispose();
    }
}
