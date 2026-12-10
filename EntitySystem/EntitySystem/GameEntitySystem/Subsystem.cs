using System;
using TemplatesDatabase;

namespace GameEntitySystem {
    public abstract class Subsystem : IDisposable {
        internal Project m_project;

        internal ValuesDictionary m_valuesDictionary;

        public Project Project => m_project;

        public ValuesDictionary ValuesDictionary => m_valuesDictionary;

        public Subsystem() { }

        public virtual void OnEntityAdded(Entity entity) { }

        public virtual void OnEntityRemoved(Entity entity) { }

        // 世界数据加载前绑定其他子系统。
        public virtual void BindDependencies() { }

        public virtual void Load(ValuesDictionary valuesDictionary) { }

        // 子系统和实体都准备好后启动相关工作。
        public virtual void OnProjectReady() { }

        public virtual void Save(ValuesDictionary valuesDictionary) { }

        // 项目清理前停止并等待后台作业。此时实体和其他子系统仍可读取。
        public virtual void StopBackgroundWork() { }

        public virtual void Dispose() { }

        internal void DisposeInternal() {
            GC.SuppressFinalize(this);
            Dispose();
        }

        public virtual void Initialize(Project project, ValuesDictionary valuesDictionary) {
            if (valuesDictionary.DatabaseObject.Type != project.GameDatabase.MemberSubsystemTemplateType) {
                throw new InvalidOperationException("ValuesDictionary has invalid type.");
            }
            m_project = project;
            m_valuesDictionary = valuesDictionary;
        }

        internal void AttachToProject(Project project) {
            ArgumentNullException.ThrowIfNull(project);
            if (m_project != null && !ReferenceEquals(m_project, project)) {
                throw new InvalidOperationException("子系统已经绑定到其他项目。");
            }
            m_project = project;
        }
    }
}
