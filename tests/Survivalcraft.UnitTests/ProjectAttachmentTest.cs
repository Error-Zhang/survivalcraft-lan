using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public class ProjectAttachmentTest {
    [Fact]
    public void AttachesOneShotSequenceBeforeNotifyingNewEntitiesOnce() {
        TrackingProject project = new() { PostponeFireEntityAddedEvents = false };
        Entity existing = new() { m_project = project };
        Entity first = new() { m_project = project };
        Entity second = new() { m_project = project };
        project.AddEntity(existing);
        project.Added.Clear();
        project.BeforeNotification = () => {
            Assert.False(project.PostponeFireEntityAddedEvents);
            Assert.Same(first, project.FindEntity(first.Id));
            Assert.Same(second, project.FindEntity(second.Id));
        };

        int enumerations = 0;
        project.AttachEntities(Enumerate(), fireAddedEvents: true);

        Assert.Equal(1, enumerations);
        Assert.Equal(new[] { first, second }, project.Added);

        IEnumerable<Entity> Enumerate() {
            Assert.Equal(1, ++enumerations);
            yield return existing;
            yield return first;
            yield return second;
            yield return first;
        }
    }

    [Fact]
    public void FailedAttachmentRestoresNotificationModeAndNotifiesRegisteredPrefix() {
        TrackingProject project = new() { PostponeFireEntityAddedEvents = false };
        Entity first = new() { m_project = project };
        Entity foreign = new() { m_project = new Project() };

        Exception exception = Assert.Throws<Exception>(() => project.AttachEntities([first, foreign], fireAddedEvents: true));

        Assert.Contains("does not belong", exception.Message);
        Assert.False(project.PostponeFireEntityAddedEvents);
        Assert.Same(first, project.FindEntity(first.Id));
        Assert.Same(first, Assert.Single(project.Added));

        Entity next = new() { m_project = project };
        project.AddEntity(next);
        Assert.Equal(new[] { first, next }, project.Added);
    }

    [Fact]
    public void AttachmentFailureRemainsTheFirstCauseWhenNotificationFails() {
        InvalidOperationException attachmentFailure = new("enumeration failed");
        InvalidOperationException notificationFailure = new("notification failed");
        TrackingProject project = new() { BeforeNotification = () => throw notificationFailure };
        Entity entity = new() { m_project = project };

        AggregateException failure = Assert.Throws<AggregateException>(() => project.AttachEntities(Enumerate(), fireAddedEvents: true));

        Assert.Equal(new[] { attachmentFailure, notificationFailure }, failure.InnerExceptions);
        Assert.True(project.PostponeFireEntityAddedEvents);
        Assert.True(entity.IsAddedToProject);

        IEnumerable<Entity> Enumerate() {
            yield return entity;
            throw attachmentFailure;
        }
    }

    [Fact]
    public void ReentrantAttachmentKeepsTheReservedIdAndNotifiesEachEntityOnce() {
        TrackingProject project = new() { PostponeFireEntityAddedEvents = false };
        Entity original = new() { m_project = project, Id = 19 };
        Entity collision = new() { m_project = project, Id = 19 };
        project.BeforeEntityAdded += (_, args) => {
            if (args.Entity == original) {
                Assert.Null(project.FindEntity(original.Id));
                project.AddEntity(original);
                project.AddEntity(collision);
            }
        };

        project.AddEntity(original);

        Assert.Equal(19, original.Id);
        Assert.NotEqual(original.Id, collision.Id);
        Assert.Same(original, project.FindEntity(original.Id));
        Assert.Same(collision, project.FindEntity(collision.Id));
        Assert.Equal(new[] { collision, original }, project.Added);
    }

    [Fact]
    public void AFailedBeforeAddCallbackReleasesTheIdForAnotherEntity() {
        Project project = new();
        Entity first = new() { m_project = project, Id = 51 };
        Entity replacement = new() { m_project = project, Id = first.Id };
        project.BeforeEntityAdded += (_, args) => {
            if (args.Entity == first) {
                throw new InvalidOperationException("调用失败");
            }
        };

        Assert.Throws<InvalidOperationException>(() => project.AddEntity(first));
        Assert.False(first.IsAddedToProject);
        Assert.Empty(project.Entities);

        project.AddEntity(replacement);
        Assert.Same(replacement, project.FindEntity(51));
        Assert.Throws<InvalidOperationException>(() => replacement.Id = 52);
    }

    [Fact]
    public void RemovalCallbackCanReuseAnIdWithoutTheOldEntityRetainingOwnership() {
        Project project = new();
        Entity current = new() { m_project = project, Id = 71 };
        Entity replacement = new() { m_project = project, Id = current.Id };
        current.m_components = [new CallbackComponent() {
            Removed = () => {
                Assert.Null(project.FindEntity(current.Id));
                project.AddEntity(current);
                Assert.False(current.IsAddedToProject);
                project.AddEntity(replacement);
            }
        }];
        project.AddEntity(current);

        project.RemoveEntity(current, disposeEntity: true);

        Assert.Same(replacement, Assert.Single(project.Entities));
        Assert.Same(replacement, project.FindEntity(71));
        Assert.Throws<ObjectDisposedException>(() => project.AddEntity(current));
    }

    [Fact]
    public void RemovedEntityDoesNotReachRemainingAddedCallbacks() {
        Project project = new() { PostponeFireEntityAddedEvents = false };
        Entity entity = new() { m_project = project };
        int lateAdded = 0;
        entity.m_components = [
            new CallbackComponent { Added = () => project.RemoveEntity(entity, disposeEntity: false) },
            new CallbackComponent { Added = () => lateAdded++ }
        ];

        project.AddEntity(entity);

        Assert.False(entity.IsAddedToProject);
        Assert.Null(project.FindEntity(entity.Id));
        Assert.Equal(0, lateAdded);
    }

    [Fact]
    public void SubsystemLookupFollowsRegisteredOrderAndPublishesStableReadOnlyViews() {
        Project project = new();
        DatabaseObjectType subsystemType = new("Subsystem", false);
        subsystemType.InitializeRelations(null, null, null);
        ProbeSubsystem first = new() { m_valuesDictionary = new ValuesDictionary { DatabaseObject = new(subsystemType, "First") } };
        ProbeSubsystem second = new() { m_valuesDictionary = new ValuesDictionary { DatabaseObject = new(subsystemType, "Second") } };
        project.RegisterSubsystem(first);
        project.RegisterSubsystem(second);
        IReadOnlyList<Subsystem> before = project.Subsystems;
        Assert.Same(first, project.FindSubsystem<ProbeSubsystem>());
        Assert.Same(second, project.FindSubsystem("Second", true));
        Assert.Same(first, project.FindSubsystem<ProbeSubsystem>("First", true));
        Assert.Throws<NotSupportedException>(() => ((IList<Subsystem>)before).Clear());

        project.MoveSubsystem(second, 0);

        Assert.Equal(new Subsystem[] { first, second }, before);
        Assert.Equal(new Subsystem[] { second, first }, project.Subsystems);
        Assert.Equal(new[] { second, first }, project.FindSubsystems<ProbeSubsystem>());
        Assert.Same(second, project.FindSubsystem<ProbeSubsystem>());
    }

    [Fact]
    public void DisposeDetachesIndexedEntitiesAndStillReleasesSubsystemsAfterFailure() {
        Project project = new();
        Entity entity = new() { m_project = project, Id = 101 };
        InvalidOperationException failure = new("释放失败");
        entity.m_components = [new CallbackComponent { Disposed = () => throw failure }];
        ProbeSubsystem subsystem = new();
        project.RegisterSubsystem(subsystem);
        project.AddEntity(entity);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(project.Dispose));

        Assert.False(entity.IsAddedToProject);
        Assert.Null(project.FindEntity(entity.Id));
        Assert.Empty(project.Entities);
        Assert.Empty(project.Subsystems);
        Assert.True(subsystem.IsDisposed);
        project.Dispose();
        Assert.Throws<ObjectDisposedException>(() => project.AddEntity(new Entity { m_project = project }));
    }

    [Fact]
    public void EntityAttachmentObserversRemainIsolatedWhenAnotherProjectIsDisposed() {
        using Project first = new() { PostponeFireEntityAddedEvents = false };
        using Project second = new() { PostponeFireEntityAddedEvents = false };
        List<(object Sender, Entity Entity)> firstAdded = [];
        List<(object Sender, Entity Entity)> firstRemoved = [];
        List<(object Sender, Entity Entity)> secondAdded = [];
        List<(object Sender, Entity Entity)> secondRemoved = [];
        first.EntityAdded += (sender, args) => firstAdded.Add((sender, args.Entity));
        first.EntityRemoved += (sender, args) => firstRemoved.Add((sender, args.Entity));
        second.EntityAdded += (sender, args) => secondAdded.Add((sender, args.Entity));
        second.EntityRemoved += (sender, args) => secondRemoved.Add((sender, args.Entity));
        Entity firstEntity = new() { m_project = first, m_components = [] };
        Entity secondEntity = new() { m_project = second, m_components = [] };

        first.AddEntity(firstEntity);
        second.AddEntity(secondEntity);
        first.RemoveEntity(firstEntity, disposeEntity: true);

        Assert.Equal((first, firstEntity), Assert.Single(firstAdded));
        Assert.Equal((first, firstEntity), Assert.Single(firstRemoved));
        Assert.Equal((second, secondEntity), Assert.Single(secondAdded));
        Assert.Empty(secondRemoved);

        first.Dispose();
        Entity next = new() { m_project = second, m_components = [] };
        second.AddEntity(next);
        second.RemoveEntity(secondEntity, disposeEntity: true);
        second.RemoveEntity(next, disposeEntity: true);

        Assert.Single(firstAdded);
        Assert.Single(firstRemoved);
        Assert.Equal([(second, secondEntity), (second, next)], secondAdded);
        Assert.Equal([(second, secondEntity), (second, next)], secondRemoved);
    }

    [Fact]
    public void ConstructionAndLoadCallbacksBelongToTheProjectThatRegisteredThem() {
        GameDatabase database = CreateDatabase();
        DatabaseObject projectTemplate = new(database.ProjectTemplateType, "TestProject");
        DatabaseObject entityTemplate = new(database.EntityTemplateType, "TestEntity");
        List<(string Stage, Project Project)> firstLoad = [];
        List<(string Stage, Project Project)> secondLoad = [];
        List<Entity> firstInitialized = [];
        List<Entity> secondInitialized = [];
        using Project first = CreateProject(firstLoad, firstInitialized);
        using Project second = CreateProject(secondLoad, secondInitialized);

        Assert.Equal([("before", first), ("loaded", first)], firstLoad);
        Assert.Equal([("before", second), ("loaded", second)], secondLoad);

        Entity firstEntity = first.CreateEntity(new ValuesDictionary { DatabaseObject = entityTemplate });
        Entity secondEntity = second.CreateEntity(new ValuesDictionary { DatabaseObject = entityTemplate });
        first.AddEntity(firstEntity);
        second.AddEntity(secondEntity);
        Assert.Same(firstEntity, Assert.Single(firstInitialized));
        Assert.Same(secondEntity, Assert.Single(secondInitialized));

        first.Dispose();
        Entity next = second.CreateEntity(new ValuesDictionary { DatabaseObject = entityTemplate });
        second.AddEntity(next);

        Assert.Single(firstInitialized);
        Assert.Equal([secondEntity, next], secondInitialized);
        Assert.Same(second, next.Project);

        Project CreateProject(List<(string Stage, Project Project)> loading, List<Entity> initialized) =>
            new(database, new ProjectData { ValuesDictionary = new ValuesDictionary { DatabaseObject = projectTemplate } }, project => {
                project.BeforeSubsystemsAndEntitiesLoad += owner => loading.Add(("before", owner));
                project.Loaded += owner => loading.Add(("loaded", owner));
                project.EntityComponentsInitialized += (entity, _) => initialized.Add(entity);
                return null;
            });
    }

    [Fact]
    public void TolerantEntityLoadingSkipsNonDictionaryValuesAndContinues() {
        GameDatabase database = CreateDatabase();
        _ = new DatabaseObject(database.EntityTemplateType, "Entity") { NestingParent = database.Database.Root };
        ValuesDictionary values = new() {
            { "1", 7 },
            { "2", new ValuesDictionary { { "Id", 71 }, { "Name", "Entity" }, { "Overrides", new ValuesDictionary() } } }
        };

        EntityData result = Assert.Single(new EntityDataList(database, values, ignoreInvalidEntities: true).EntitiesData);
        Assert.Equal(71, result.Id);
        Assert.Throws<InvalidDataException>(() => new EntityDataList(database, values, ignoreInvalidEntities: false));
    }

    static GameDatabase CreateDatabase(IReadOnlyDictionary<string, TemplateTypeBinding> bindings = null) {
        string[] typeNames = ["ProjectTemplate", "MemberSubsystemTemplate", "SubsystemTemplate", "EntityTemplate",
            "MemberComponentTemplate", "ComponentTemplate", "ParameterSet", "Parameter"];
        DatabaseObjectType rootType = new("Root", false);
        rootType.InitializeRelations(null, null, null);
        DatabaseObjectType[] types = typeNames.Select(name => new DatabaseObjectType(name, false)).ToArray();
        foreach (DatabaseObjectType type in types) {
            type.InitializeRelations([rootType], null, null);
        }
        Database root = new(new DatabaseObject(rootType, "Root"), [rootType, .. types]);
        return bindings == null ? new GameDatabase(root) : new GameDatabase(root, bindings);
    }

    [Fact]
    public void SavingEntitiesPreservesTheActualIdsAndInputOrder() {
        const string componentClass = "Test.SaveProbe";
        List<int> savedIds = [];
        GameDatabase database = CreateDatabase(new Dictionary<string, TemplateTypeBinding> {
            [componentClass] = new(typeof(SaveProbeComponent), () => new SaveProbeComponent(savedIds))
        });
        DatabaseObject projectTemplate = new(database.ProjectTemplateType, "TestProject");
        DatabaseObject entityTemplate = new(database.EntityTemplateType, "TestEntity");
        DatabaseObject memberTemplate = new(database.MemberComponentTemplateType, "SaveProbe");
        ValuesDictionary templateValues = new() { DatabaseObject = entityTemplate };
        ValuesDictionary memberValues = new() { DatabaseObject = memberTemplate };
        memberValues.SetValue("Class", componentClass);
        memberValues.SetValue("IsOptional", false);
        memberValues.SetValue("LoadOrder", 0);
        templateValues.SetValue(memberTemplate.Name, memberValues);
        using Project project = new(database, new ProjectData { ValuesDictionary = new ValuesDictionary { DatabaseObject = projectTemplate } });
        Entity first = project.CreateEntity(templateValues, 972);
        Entity second = project.CreateEntity(templateValues, 13);
        Entity third = project.CreateEntity(templateValues, 431);
        project.AddEntities([second, third, first]);
        int enumerations = 0;

        EntityDataList save = project.SaveEntities(Enumerate());
        ValuesDictionary encoded = new();
        save.Save(encoded);

        Assert.Equal([first, second, third], save.Entities);
        Assert.Equal([972, 13, 431], savedIds);
        Assert.Equal(savedIds, save.EntitiesData.Select(data => data.Id));
        Assert.Equal(savedIds, encoded.Values.Cast<ValuesDictionary>().Select(data => data.GetValue<int>("Id")));
        Assert.Equal(savedIds, save.EntitiesData.Select(data =>
            data.ValuesDictionary.GetValue<ValuesDictionary>(memberTemplate.Name).GetValue<int>("PersistedValue")));

        IEnumerable<Entity> Enumerate() {
            Assert.Equal(1, ++enumerations);
            yield return first;
            yield return second;
            yield return third;
        }
    }

    [Fact]
    public void SubsystemSnapshotKeepsTheTemplateAndNextIdWithoutSavingAttachedEntities() {
        GameDatabase database = CreateDatabase();
        DatabaseObject template = new(database.ProjectTemplateType, "SubsystemSnapshot");
        using Project project = new(database, new ProjectData { ValuesDictionary = new ValuesDictionary { DatabaseObject = template } });
        project.RegisterSubsystem(new SnapshotSubsystem {
            m_valuesDictionary = new ValuesDictionary { DatabaseObject = new DatabaseObject(database.MemberSubsystemTemplateType, "Probe") }
        });
        project.AddEntity(new Entity { Id = 237, m_project = project, m_components = [] });

        ProjectData snapshot = project.SaveSubsystems();

        Assert.Same(template, snapshot.ValuesDictionary.DatabaseObject);
        Assert.Equal(238, snapshot.NextEntityID);
        Assert.Equal(42, snapshot.ValuesDictionary.GetValue<ValuesDictionary>("Probe").GetValue<int>("Value"));
        Assert.Null(snapshot.EntityDataList);
    }

    sealed class SnapshotSubsystem : Subsystem {
        public override void Save(ValuesDictionary valuesDictionary) => valuesDictionary.SetValue("Value", 42);
    }

    sealed class SaveProbeComponent(List<int> savedIds) : Component {
        public override void Save(ValuesDictionary valuesDictionary) {
            savedIds.Add(Entity.Id);
            valuesDictionary.SetValue("PersistedValue", Entity.Id);
        }
    }

    sealed class CallbackComponent : Component {
        public Action Added { get; init; }
        public Action Removed { get; init; }
        public Action Disposed { get; init; }

        public override void OnEntityAdded() => Added?.Invoke();
        public override void OnEntityRemoved() => Removed?.Invoke();
        public override void Dispose() => Disposed?.Invoke();
    }

    sealed class ProbeSubsystem : Subsystem {
        public bool IsDisposed { get; private set; }

        public override void Dispose() => IsDisposed = true;
    }

    sealed class TrackingProject : Project {
        public List<Entity> Added { get; } = [];
        public Action BeforeNotification { get; set; }

        public override void FireEntityAddedEvents(Entity entity) {
            BeforeNotification?.Invoke();
            Added.Add(entity);
        }
    }

}
