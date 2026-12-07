using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using Engine;
using TemplatesDatabase;

namespace GameEntitySystem {
    public partial class Project : IDisposable {
        public GameDatabase m_gameDatabase;

        public DatabaseObject m_projectTemplate;

        bool m_disposed;

        public virtual GameDatabase GameDatabase => m_gameDatabase;

        public virtual DatabaseObject ProjectTemplate => m_projectTemplate;

        // 应用通过项目实例注册自己的运行时服务。
        public virtual object RuntimeServices { get; private set; }

        public event EventHandler<EntityAddRemoveEventArgs> BeforeEntityAdded;
        public event EventHandler<EntityAddRemoveEventArgs> EntityAdded;
        public event EventHandler<EntityAddRemoveEventArgs> EntityRemoved;
        public event Action<Entity, List<KeyValuePair<int, Component>>> EntityComponentsInitialized;
        public event Action<Project> BeforeSubsystemsAndEntitiesLoad;
        public event Action<Project> Loaded;

        public Project() { }
        public Project(GameDatabase gameDatabase, ProjectData projectData, Func<Project, object> runtimeServicesFactory = null) {
            List<Entity> entities = [];
            try {
                m_gameDatabase = gameDatabase;
                m_projectTemplate = projectData.ValuesDictionary.DatabaseObject;
                RuntimeServices = runtimeServicesFactory?.Invoke(this);
                RegisterDeclaredSubsystems(gameDatabase, projectData.ValuesDictionary);
                if (projectData.EntityDataList != null) {
                    entities = InitializeEntities(projectData.EntityDataList);
                    NextEntityID = projectData.NextEntityID;
                    AddEntities(entities);
                }
                BeforeSubsystemsAndEntitiesLoad?.Invoke(this);
                Subsystem[] declaredSubsystems = m_subsystems.ToArray();
                foreach (Subsystem subsystem in declaredSubsystems) {
                    subsystem.BindDependencies();
                }
                IReadOnlyList<string> loadOrder = SubsystemDependencies.GetLoadOrder(m_projectTemplate.Name,
                    declaredSubsystems.Select(subsystem => subsystem.ValuesDictionary));
                foreach (string name in loadOrder) {
                    Subsystem subsystem = m_subsystemsByName[name];
                    subsystem.Load(subsystem.ValuesDictionary);
                }
                LoadEntities(projectData.EntityDataList, entities);
                foreach (Subsystem subsystem in declaredSubsystems) {
                    subsystem.OnProjectReady();
                }
                Loaded?.Invoke(this);
            }
            catch (Exception loadError) {
                List<Exception> errors = [loadError];
                // 附加途中失败时，尚未交给项目的实体也需要释放。
                DisposeDetachedEntities(entities, errors);
                try {
                    Dispose();
                }
                catch (Exception cleanupError) {
                    errors.Add(cleanupError);
                }
                Log.Error(loadError);
                if (errors.Count > 1) {
                    throw new AggregateException(errors);
                }
                throw;
            }
        }

        internal void NotifyEntityComponentsInitialized(Entity entity, List<KeyValuePair<int, Component>> components) =>
            EntityComponentsInitialized?.Invoke(entity, components);

        public virtual void Dispose() {
            if (m_disposed) {
                return;
            }
            if (m_replacingEntities) {
                throw new InvalidOperationException("实体替换期间不能释放项目。");
            }
            m_disposed = true;
            IReadOnlyList<Subsystem> subsystems = Subsystems;
            List<Exception> errors = null;
            foreach (Subsystem subsystem in subsystems) {
                try {
                    subsystem.StopBackgroundWork();
                }
                catch (Exception error) {
                    (errors ??= []).Add(error);
                }
            }
            Entity[] entities = m_entitiesById.Values.ToArray();
            m_entitiesById.Clear();
            m_reservedEntityIds.Clear();
            foreach (Entity entity in entities) {
                entity.State = Entity.ProjectState.Detached;
            }
            foreach (Entity entity in entities) {
                try {
                    entity.DisposeInternal();
                }
                catch (Exception error) {
                    (errors ??= []).Add(error);
                }
            }
            foreach (Subsystem subsystem in subsystems) {
                try {
                    subsystem.DisposeInternal();
                }
                catch (Exception error) {
                    (errors ??= []).Add(error);
                }
            }
            m_subsystems.Clear();
            m_subsystemsByName.Clear();
            InvalidateSubsystemViews();
            if (RuntimeServices is IDisposable services) {
                try {
                    services.Dispose();
                }
                catch (Exception error) {
                    (errors ??= []).Add(error);
                }
            }
            RuntimeServices = null;
            BeforeEntityAdded = null;
            EntityRemoved = null;
            EntityAdded = null;
            EntityComponentsInitialized = null;
            BeforeSubsystemsAndEntitiesLoad = null;
            Loaded = null;
            GC.SuppressFinalize(this);
            if (errors is { Count: 1 }) {
                ExceptionDispatchInfo.Throw(errors[0]);
            }
            if (errors != null) {
                throw new AggregateException(errors);
            }
        }
    }
}
