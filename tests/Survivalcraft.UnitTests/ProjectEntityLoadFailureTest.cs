using System.Xml.Linq;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ProjectEntityLoadFailureTest {
    [Fact]
    public void FailedCreateEntityDisposesTheDetachedEntityAndPreservesTheLoadError() {
        LoadFixture fixture = new() { LoadFailureId = 11 };
        using Project project = new(fixture.Database, fixture.CreateProjectData());

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
            project.CreateEntity(fixture.Database.CreateEntityTemplateValues(fixture.EntityTemplate), 11));

        Assert.Contains(fixture.EntityTemplate.Name, failure.Message);
        Assert.Same(fixture.LoadFailure, failure.GetBaseException());
        Assert.Equal([11], fixture.LoadedIds);
        Assert.Empty(project.Entities);
        TrackingComponent component = Assert.Single(fixture.Created);
        Assert.Equal(1, component.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => project.AddEntity(component.Entity));
    }

    [Fact]
    public void FailedBatchLoadDisposesTheLoadedPrefixTheFailedEntityAndTheUnloadedSuffix() {
        LoadFixture fixture = new() { LoadFailureId = 22, DisposeFailureId = 21 };
        using Project project = new(fixture.Database, fixture.CreateProjectData());
        EntityDataList data = fixture.CreateEntityData(21, 22, 23);

        AggregateException failure = Assert.Throws<AggregateException>(() => project.InitializeAndLoadEntities(data));

        Assert.Collection(failure.InnerExceptions,
            loadError => Assert.Same(fixture.LoadFailure, loadError.GetBaseException()),
            cleanupError => Assert.Same(fixture.DisposeFailure, cleanupError.GetBaseException()));
        Assert.Equal([21, 22], fixture.LoadedIds);
        Assert.Equal([21, 22, 23], fixture.Created.Select(component => component.Entity.Id));
        Assert.Empty(project.Entities);
        Assert.All(fixture.Created, component => {
            Assert.Equal(1, component.DisposeCount);
            Assert.Throws<ObjectDisposedException>(() => project.AddEntity(component.Entity));
        });
    }

    [Fact]
    public void FailedProjectAttachmentAlsoDisposesEntitiesThatWereNeverAttached() {
        LoadFixture fixture = new();
        ProjectData data = fixture.CreateProjectData();
        data.EntityDataList = fixture.CreateEntityData(31, 32, 33);
        InvalidOperationException attachmentFailure = new("Test attachment failure.");
        List<int> attachmentAttempts = [];
        Project attemptedProject = null;
        bool prefixWasAttached = false;

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
            new Project(fixture.Database, data, project => {
                attemptedProject = project;
                project.BeforeEntityAdded += (_, args) => {
                    attachmentAttempts.Add(args.Entity.Id);
                    if (args.Entity.Id == 32) {
                        prefixWasAttached = project.FindEntity(31)?.IsAddedToProject == true;
                        throw attachmentFailure;
                    }
                };
                return null;
            }));

        Assert.Same(attachmentFailure, failure);
        Assert.Equal([31, 32], attachmentAttempts);
        Assert.True(prefixWasAttached);
        Assert.Empty(fixture.LoadedIds);
        Assert.Empty(attemptedProject.Entities);
        Assert.Equal([31, 32, 33], fixture.Created.Select(component => component.Entity.Id));
        Assert.All(fixture.Created, component => {
            Assert.False(component.Entity.IsAddedToProject);
            Assert.Equal(1, component.DisposeCount);
        });
    }

    sealed class LoadFixture {
        const string ProbeClassName = "Test.EntityLoadProbe";

        public readonly GameDatabase Database;
        public readonly DatabaseObject EntityTemplate;
        readonly DatabaseObject m_projectTemplate;

        public readonly List<TrackingComponent> Created = [];
        public readonly List<int> LoadedIds = [];
        public readonly InvalidOperationException LoadFailure = new("Test component load failure.");
        public readonly InvalidOperationException DisposeFailure = new("Test component disposal failure.");
        public int? LoadFailureId { get; init; }
        public int? DisposeFailureId { get; init; }

        public LoadFixture() {
            Database = new GameDatabase(YamlGameDatabaseTest.BuildBuiltInDatabase(), new Dictionary<string, TemplateTypeBinding> {
                [ProbeClassName] = new(typeof(TrackingComponent), () => new TrackingComponent(this))
            });
            DatabaseObject root = Database.Database.Root;
            m_projectTemplate = new DatabaseObject(Database.ProjectTemplateType, "ProjectEntityLoadFailure") { NestingParent = root };
            EntityTemplate = new DatabaseObject(Database.EntityTemplateType, "EntityLoadProbe") { NestingParent = root };
            DatabaseObject member = new(Database.MemberComponentTemplateType, "Probe") { NestingParent = EntityTemplate };
            member.SetNestedValue("Class", ProbeClassName);
            member.SetNestedValue("IsOptional", false);
            member.SetNestedValue("LoadOrder", 0);
        }

        public ProjectData CreateProjectData() => new(Database, m_projectTemplate, null);

        public EntityDataList CreateEntityData(params int[] ids) => new(Database,
            new XElement("Entities", ids.Select(id => new XElement("Entity",
                new XAttribute("Name", EntityTemplate.Name), new XAttribute("Id", id)))),
            ignoreInvalidEntities: false);
    }

    sealed class TrackingComponent(LoadFixture fixture) : Component {
        public int DisposeCount { get; private set; }

        public override void Initialize(Entity entity, ValuesDictionary valuesDictionary) {
            base.Initialize(entity, valuesDictionary);
            fixture.Created.Add(this);
        }

        public override void Load(ValuesDictionary valuesDictionary, IdToEntityMap idToEntityMap) {
            fixture.LoadedIds.Add(Entity.Id);
            if (Entity.Id == fixture.LoadFailureId) {
                throw fixture.LoadFailure;
            }
        }

        public override void Dispose() {
            DisposeCount++;
            if (Entity.Id == fixture.DisposeFailureId) {
                throw fixture.DisposeFailure;
            }
        }
    }
}