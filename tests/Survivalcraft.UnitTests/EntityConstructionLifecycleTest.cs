using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class EntityConstructionLifecycleTest {
    [Fact]
    public void InitializationFailureDisposesBothPreviouslyCreatedAndFailingComponents() {
        InvalidOperationException initializeError = new("初始化失败。");
        InvalidOperationException disposeError = new("回滚释放失败。");
        ProbeComponent first = new() { DisposeAction = () => throw disposeError };
        ProbeComponent broken = new() { InitializeError = initializeError };
        ProbeComponent uncreated = new();
        using Project project = CreateProject(out ValuesDictionary template, first, broken, uncreated);

        AggregateException error = Assert.Throws<AggregateException>(() => new Entity(project, template));

        Assert.Equal([initializeError, disposeError], error.InnerExceptions);
        Assert.Equal(1, first.Disposals);
        Assert.Equal(1, broken.Disposals);
        Assert.Equal(0, uncreated.Disposals);
    }

    [Fact]
    public void FailingHookReleasesOriginalAndAddedComponentsOnce() {
        InvalidOperationException hookError = new("排序钩子失败。");
        ProbeComponent removed = new();
        ProbeComponent retained = new();
        ProbeComponent added = new();
        using Project project = CreateProject(out ValuesDictionary template, removed, retained);
        project.EntityComponentsInitialized += (_, components) => {
            components[0] = new(5, added);
            components.Add(new(6, added));
            throw hookError;
        };

        Assert.Same(hookError, Assert.Throws<InvalidOperationException>(() => new Entity(project, template)));

        Assert.Equal(1, removed.Disposals);
        Assert.Equal(1, retained.Disposals);
        Assert.Equal(1, added.Disposals);
    }

    [Fact]
    public void FailingHookReleasesAddedComponentRemovedBeforeFailureAndAggregatesErrors() {
        InvalidOperationException hookError = new("排序钩子失败。");
        InvalidOperationException disposeError = new("新增组件释放失败。");
        ProbeComponent original = new();
        ProbeComponent added = new() { DisposeAction = () => throw disposeError };
        using Project project = CreateProject(out ValuesDictionary template, original);
        project.EntityComponentsInitialized += (_, components) => {
            components.Add(10, added);
            components.RemoveAt(components.Count - 1);
            throw hookError;
        };

        AggregateException error = Assert.Throws<AggregateException>(() => new Entity(project, template));

        Assert.Equal([hookError, disposeError], error.InnerExceptions);
        Assert.Equal(1, original.Disposals);
        Assert.Equal(1, added.Disposals);
    }

    [Fact]
    public void SuccessfulHookReleasesAddedComponentRemovedBeforeCommit() {
        ProbeComponent original = new();
        ProbeComponent added = new();
        using Project project = CreateProject(out ValuesDictionary template, original);
        project.EntityComponentsInitialized += (_, components) => {
            components.Add(10, added);
            components.RemoveAt(components.Count - 1);
        };

        Entity entity = new(project, template);

        Assert.Same(original, Assert.Single(entity.Components));
        Assert.Equal(0, original.Disposals);
        Assert.Equal(1, added.Disposals);
        entity.Dispose();
        Assert.Equal(1, original.Disposals);
    }

    [Fact]
    public void ConstructionHookCannotAttachAnEntityBeforeItsComponentsAreReady() {
        ProbeComponent component = new();
        using Project project = CreateProject(out ValuesDictionary template, component);
        project.EntityComponentsInitialized += (entity, _) => project.AddEntity(entity);

        Assert.Throws<InvalidOperationException>(() => new Entity(project, template));

        Assert.Empty(project.Entities);
        Assert.Null(project.FindEntity(1));
        Assert.Equal(1, component.Disposals);
        project.Dispose();
        Assert.Equal(1, component.Disposals);
    }

    [Fact]
    public void SuccessfulHookKeepsItsSortedReplacementAndDisposesDiscardedTemplateComponent() {
        ProbeComponent removed = new();
        ProbeComponent retained = new();
        ProbeComponent added = new();
        using Project project = CreateProject(out ValuesDictionary template, removed, retained);
        project.EntityComponentsInitialized += (_, components) => {
            components[0] = new(5, added);
            components.Add(new(-1, added));
        };

        Entity entity = new(project, template);

        Assert.Equal<Component>([added, retained, added], entity.Components);
        Assert.Equal(1, removed.Disposals);
        Assert.Equal(0, retained.Disposals);
        Assert.Equal(0, added.Disposals);

        entity.Dispose();

        Assert.Equal(1, removed.Disposals);
        Assert.Equal(1, retained.Disposals);
        Assert.Equal(1, added.Disposals);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DiscardedComponentsCannotModifyTheSelectedListWhileDisposing(bool failOnDispose) {
        InvalidOperationException cleanupError = new("移出的组件释放失败。");
        EntityComponentInitializationContext hookList = null;
        ProbeComponent replacement = new();
        ProbeComponent discarded = new() { DisposeAction = () => {
            hookList.Clear();
            if (failOnDispose) {
                throw cleanupError;
            }
        } };
        using Project project = CreateProject(out ValuesDictionary template, discarded);
        project.EntityComponentsInitialized += (_, components) => {
            hookList = components;
            components[0] = new(0, replacement);
        };

        if (failOnDispose) {
            Assert.Same(cleanupError, Assert.Throws<InvalidOperationException>(() => new Entity(project, template)));
        }
        else {
            Entity entity = new(project, template);
            Assert.Same(replacement, Assert.Single(entity.Components));
            entity.Dispose();
        }

        Assert.Equal(1, discarded.Disposals);
        Assert.Equal(1, replacement.Disposals);
    }

    [Fact]
    public void DisposeContinuesInOriginalOrderWhenCallbacksThrowOrChangeTheList() {
        InvalidOperationException firstError = new("第一个组件释放失败。");
        InvalidOperationException secondError = new("第二个组件释放失败。");
        List<int> order = [];
        Entity entity = new();
        ProbeComponent first = new() { DisposeAction = () => {
            order.Add(1);
            entity.ClearComponentsForTesting();
            entity.Dispose();
            throw firstError;
        } };
        ProbeComponent second = new() { DisposeAction = () => {
            order.Add(2);
            throw secondError;
        } };
        ProbeComponent last = new() { DisposeAction = () => order.Add(3) };
        entity.SetComponentsForTesting([first, second, first, last]);

        AggregateException error = Assert.Throws<AggregateException>(entity.Dispose);
        entity.Dispose();

        Assert.Equal([firstError, secondError], error.InnerExceptions);
        Assert.Equal([1, 2, 3], order);
        Assert.Equal(1, first.Disposals);
        Assert.Equal(1, second.Disposals);
        Assert.Equal(1, last.Disposals);
    }

    static Project CreateProject(out ValuesDictionary template, params ProbeComponent[] probes) {
        string[] typeNames = ["ProjectTemplate", "MemberSubsystemTemplate", "SubsystemTemplate", "EntityTemplate",
            "MemberComponentTemplate", "ComponentTemplate", "ParameterSet", "Parameter"];
        DatabaseObjectType rootType = new("Root", false);
        rootType.InitializeRelations(null, null, null);
        DatabaseObjectType[] types = typeNames.Select(name => new DatabaseObjectType(name, false)).ToArray();
        foreach (DatabaseObjectType type in types) {
            type.InitializeRelations([rootType], null, null);
        }
        Database graph = new(new DatabaseObject(rootType, "Root"), [rootType, .. types]);
        Dictionary<string, TemplateTypeBinding> factories = [];
        for (int i = 0; i < probes.Length; i++) {
            ProbeComponent probe = probes[i];
            factories.Add($"Probe{i}", new(typeof(ProbeComponent), () => probe));
        }
        GameDatabase database = new(graph, factories);
        template = new ValuesDictionary { DatabaseObject = new DatabaseObject(database.EntityTemplateType, "TestEntity") };
        int order = 0;
        foreach (string name in factories.Keys) {
            ValuesDictionary member = new() {
                { "IsOptional", false },
                { "Class", name },
                { "LoadOrder", order++ }
            };
            member.DatabaseObject = new DatabaseObject(database.MemberComponentTemplateType, name);
            template.Add(name, member);
        }
        return new Project { m_gameDatabase = database };
    }

    sealed class ProbeComponent : Component {
        public Exception InitializeError { get; init; }
        public Action DisposeAction { get; init; }
        public int Disposals { get; private set; }

        public override void Initialize(Entity entity, ValuesDictionary valuesDictionary) {
            base.Initialize(entity, valuesDictionary);
            if (InitializeError != null) {
                throw InitializeError;
            }
        }

        public override void Dispose() {
            Disposals++;
            DisposeAction?.Invoke();
        }
    }
}
