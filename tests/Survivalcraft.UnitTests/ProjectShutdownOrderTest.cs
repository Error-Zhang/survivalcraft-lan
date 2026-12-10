using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ProjectShutdownOrderTest {
    [Fact]
    public void BackgroundWorkStopsWhileProjectIndexesAndResourcesAreStillAvailable() {
        Project project = new();
        Entity entity = new() { m_project = project, Id = 41 };
        List<string> calls = [];
        bool resourceAlive = true;
        bool reentered = false;
        ProbeSubsystem first = null;
        ProbeSubsystem second = null;
        entity.SetComponentsForTesting([new DisposeProbe(() => {
            calls.Add("释放实体");
            Assert.True(resourceAlive);
            Assert.False(entity.IsAddedToProject);
            Assert.Null(project.FindEntity(41));
        })]);
        first = new("First", StopFirst, () => calls.Add("释放第一子系统"));
        second = new("Second", StopSecond, () => {
            calls.Add("释放第二子系统");
            resourceAlive = false;
        });
        project.RegisterSubsystem(first);
        project.RegisterSubsystem(second);
        project.AddEntity(entity);

        project.Dispose();
        project.Dispose();

        Assert.Equal(["停止第一子系统", "停止第二子系统", "释放实体", "释放第一子系统", "释放第二子系统"], calls);
        Assert.False(resourceAlive);
        Assert.Empty(project.Entities);
        Assert.Empty(project.Subsystems);

        void StopFirst() {
            calls.Add("停止第一子系统");
            AssertProjectStillAvailable();
            if (!reentered) {
                reentered = true;
                project.Dispose();
            }
        }

        void StopSecond() {
            calls.Add("停止第二子系统");
            AssertProjectStillAvailable();
        }

        void AssertProjectStillAvailable() {
            Assert.True(resourceAlive);
            Assert.Same(entity, project.FindEntity(41));
            Assert.True(entity.IsAddedToProject);
            Assert.Same(first, project.FindSubsystem<ProbeSubsystem>("First", true));
            Assert.Same(second, project.FindSubsystem<ProbeSubsystem>("Second", true));
            Assert.Equal([first, second], project.Subsystems);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StopFailurePreservesTheFirstErrorAndContinuesAllCleanup(bool entityDisposalFails) {
        Project project = new();
        List<string> calls = [];
        InvalidOperationException stopFailure = new("无法停止第一子系统");
        InvalidOperationException disposeFailure = new("无法释放实体组件");
        Entity entity = new() { m_project = project, Id = 51 };
        entity.SetComponentsForTesting([new DisposeProbe(() => {
            calls.Add("释放实体");
            if (entityDisposalFails) {
                throw disposeFailure;
            }
        })]);
        project.AddEntity(entity);
        project.RegisterSubsystem(new ProbeSubsystem("First", () => {
            calls.Add("停止第一子系统");
            throw stopFailure;
        }, () => calls.Add("释放第一子系统")));
        project.RegisterSubsystem(new ProbeSubsystem("Second", () => {
            calls.Add("停止第二子系统");
            Assert.Same(entity, project.FindEntity(51));
            Assert.True(entity.IsAddedToProject);
        }, () => calls.Add("释放第二子系统")));

        Exception error = Record.Exception(project.Dispose);

        if (entityDisposalFails) {
            Assert.Equal([stopFailure, disposeFailure], Assert.IsType<AggregateException>(error).InnerExceptions);
        }
        else {
            Assert.Same(stopFailure, error);
        }
        project.Dispose();
        Assert.Equal(["停止第一子系统", "停止第二子系统", "释放实体", "释放第一子系统", "释放第二子系统"], calls);
        Assert.Empty(project.Entities);
        Assert.Empty(project.Subsystems);
    }

    sealed class ProbeSubsystem : Subsystem {
        static readonly DatabaseObjectType MemberType = CreateMemberType();
        readonly Action m_stop;
        readonly Action m_dispose;

        public ProbeSubsystem(string name, Action stop, Action dispose) {
            m_valuesDictionary = new ValuesDictionary { DatabaseObject = new DatabaseObject(MemberType, name) };
            m_stop = stop;
            m_dispose = dispose;
        }

        public override void StopBackgroundWork() => m_stop();

        public override void Dispose() => m_dispose();

        static DatabaseObjectType CreateMemberType() {
            DatabaseObjectType type = new("MemberSubsystemTemplate", false);
            type.InitializeRelations(null, null, null);
            return type;
        }
    }

    sealed class DisposeProbe(Action dispose) : Component {
        public override void Dispose() => dispose();
    }
}
