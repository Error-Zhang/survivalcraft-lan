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

    [Theory]
    [InlineData(41)]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidReplacementIdsAreRejectedBeforeCreatingCandidates(int invalidId) {
        LoadFixture fixture = new();
        using Project project = new(fixture.Database, fixture.CreateProjectData());
        Entity original = new() { m_project = project, Id = 41, m_components = [] };
        project.AddEntity(original);
        int originalNextId = project.NextEntityID;

        Assert.Throws<ArgumentException>(() => project.ReplaceEntities(fixture.CreateEntityData(41, invalidId)));

        Assert.Empty(fixture.Created);
        Assert.Same(original, Assert.Single(project.Entities));
        Assert.Equal(originalNextId, project.NextEntityID);
    }

    [Theory]
    [InlineData("initialize", 2)]
    [InlineData("load", 3)]
    [InlineData("before-add", 3)]
    public void ReplacementPreparationFailureKeepsTheOriginalEntityAndIdCounter(string stage, int createdCount) {
        LoadFixture fixture = new() { LoadFailureId = stage == "load" ? 52 : null };
        using Project project = new(fixture.Database, fixture.CreateProjectData());
        Entity original = new() { m_project = project, Id = 51, m_components = [] };
        project.AddEntity(original);
        int originalNextId = project.NextEntityID;
        InvalidOperationException failure = new("Test preparation failure.");
        int beforeAddCount = 0;
        fixture.OnInitialize = () => {
            if (stage == "initialize" && fixture.Created.Count == 2) {
                throw failure;
            }
        };
        project.BeforeEntityAdded += (_, args) => {
            beforeAddCount++;
            Assert.Same(original, project.FindEntity(51));
            Assert.Null(project.FindEntity(52));
            Assert.False(args.Entity.IsAddedToProject);
            project.AddEntity(args.Entity);
            Assert.Throws<InvalidOperationException>(() => project.AddEntity(new Entity { m_project = project, Id = 52 }));
            Assert.Throws<InvalidOperationException>(() => project.RemoveEntity(original, true));
            Assert.Throws<InvalidOperationException>(project.Dispose);
            if (stage == "before-add" && args.Entity.Id == 52) {
                project.NextEntityID = 900;
                throw failure;
            }
        };

        Exception error = Assert.Throws<InvalidOperationException>(() => project.ReplaceEntities(fixture.CreateEntityData(51, 52, 53)));

        Assert.Same(stage == "load" ? fixture.LoadFailure : failure, error.GetBaseException());
        Assert.Equal(stage == "before-add" ? 2 : 0, beforeAddCount);
        Assert.Same(original, Assert.Single(project.Entities));
        Assert.True(original.IsAddedToProject);
        Assert.Equal(originalNextId, project.NextEntityID);
        Assert.Equal(createdCount, fixture.Created.Count);
        Assert.All(fixture.Created, component => {
            Assert.Equal(1, component.DisposeCount);
            Assert.Throws<ObjectDisposedException>(() => project.AddEntity(component.Entity));
        });
    }

    [Fact]
    public void ReplacementPublishesTheWholeBatchBeforeRemovalAndFinishesNotificationsAfterErrors() {
        LoadFixture fixture = new();
        using Project project = new(fixture.Database, fixture.CreateProjectData());
        Entity first = project.CreateEntity(fixture.CreateEntityData(61).EntitiesData[0].ValuesDictionary, 61);
        Entity second = project.CreateEntity(fixture.CreateEntityData(62).EntitiesData[0].ValuesDictionary, 62);
        project.AddEntities([first, second]);
        List<string> changes = [];
        InvalidOperationException removeFailure = new("Test remove notification failure.");
        InvalidOperationException addFailure = new("Test add notification failure.");
        InvalidOperationException disposeFailure = new("Test removal disposal failure.");
        fixture.OnRemove = entity => {
            Assert.Contains(entity, new[] { first, second });
            Assert.False(entity.IsAddedToProject);
            Assert.NotSame(first, project.FindEntity(61));
            Assert.NotSame(second, project.FindEntity(62));
            Assert.True(project.FindEntity(63).IsAddedToProject);
            project.RemoveEntity(entity, true);
            if (ReferenceEquals(entity, first)) {
                throw removeFailure;
            }
        };
        fixture.OnDispose = entity => {
            if (ReferenceEquals(entity, first)) {
                throw disposeFailure;
            }
        };
        fixture.OnAdd = entity => {
            Assert.True(entity.IsAddedToProject);
            Assert.Equal(1, fixture.Created[0].DisposeCount);
            Assert.Equal(1, fixture.Created[1].DisposeCount);
            Assert.Throws<InvalidOperationException>(() => project.RemoveEntity(entity, true));
            if (entity.Id == 61) {
                throw addFailure;
            }
        };
        project.EntityRemoved += (_, args) => changes.Add($"remove {args.Entity.Id}");
        project.EntityAdded += (_, args) => changes.Add($"add {args.Entity.Id}");
        first.EntityRemoved += (_, _) => changes.Add("first removed");

        AggregateException error = Assert.Throws<AggregateException>(() => project.ReplaceEntities(fixture.CreateEntityData(61, 62, 63)));

        Assert.Equal([removeFailure, disposeFailure, addFailure], error.InnerExceptions);
        Assert.Equal(["remove 61", "first removed", "remove 62", "add 61", "add 62", "add 63"], changes);
        Assert.Equal(1, fixture.Created[0].DisposeCount);
        Assert.Equal(1, fixture.Created[1].DisposeCount);
        Assert.Equal(3, project.Entities.Count);
        foreach (TrackingComponent component in fixture.Created.Skip(2)) {
            Assert.Same(component.Entity, project.FindEntity(component.Entity.Id));
        }
        Assert.Equal(64, project.NextEntityID);
        fixture.OnRemove = null;
        project.RemoveEntity(project.FindEntity(61), true);
        Assert.Null(project.FindEntity(61));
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
        public Action OnInitialize { get; set; }
        public Action<Entity> OnAdd { get; set; }
        public Action<Entity> OnRemove { get; set; }
        public Action<Entity> OnDispose { get; set; }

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
            fixture.OnInitialize?.Invoke();
        }

        public override void OnEntityAdded() => fixture.OnAdd?.Invoke(Entity);

        public override void OnEntityRemoved() => fixture.OnRemove?.Invoke(Entity);

        public override void Load(ValuesDictionary valuesDictionary) {
            fixture.LoadedIds.Add(Entity.Id);
            if (Entity.Id == fixture.LoadFailureId) {
                throw fixture.LoadFailure;
            }
        }

        public override void Dispose() {
            DisposeCount++;
            fixture.OnDispose?.Invoke(Entity);
            if (Entity.Id == fixture.DisposeFailureId) {
                throw fixture.DisposeFailure;
            }
        }
    }
}