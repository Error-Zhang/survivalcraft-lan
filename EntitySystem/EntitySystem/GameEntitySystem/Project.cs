using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Engine;
using TemplatesDatabase;

namespace GameEntitySystem {
    public class Project : IDisposable {
        public GameDatabase m_gameDatabase;

        public DatabaseObject m_projectTemplate;

        readonly List<Subsystem> m_subsystems = [];
        readonly Dictionary<string, Subsystem> m_subsystemsByName = new(StringComparer.Ordinal);
        readonly Dictionary<Type, ReadOnlyCollection<Subsystem>> m_subsystemsByType = [];
        readonly Dictionary<int, Entity> m_entitiesById = [];
        readonly HashSet<int> m_reservedEntityIds = [];
        ReadOnlyCollection<Subsystem> m_subsystemsView;
        bool m_disposed;

        public virtual GameDatabase GameDatabase => m_gameDatabase;

        public virtual DatabaseObject ProjectTemplate => m_projectTemplate;

        public ReadOnlyCollection<Subsystem> Subsystems => m_subsystemsView ??= Array.AsReadOnly(m_subsystems.ToArray());

        public IReadOnlyCollection<Entity> Entities => m_entitiesById.Values;

        // 应用通过项目实例注册自己的运行时服务。
        public virtual object RuntimeServices { get; private set; }

        public event EventHandler<EntityAddRemoveEventArgs> BeforeEntityAdded;
        public event EventHandler<EntityAddRemoveEventArgs> EntityAdded;
        public event EventHandler<EntityAddRemoveEventArgs> EntityRemoved;
        public event Action<Entity, List<KeyValuePair<int, Component>>> EntityComponentsInitialized;
        public event Action<Project> BeforeSubsystemsAndEntitiesLoad;
        public event Action<Project> Loaded;

        public ProjectData m_projectData;

        public int NextEntityID = 1;

        public bool PostponeFireEntityAddedEvents = true;

        public Project() { }
        public Project(GameDatabase gameDatabase, ProjectData projectData, Func<Project, object> runtimeServicesFactory = null) {
            try {
                m_gameDatabase = gameDatabase;
                m_projectData = projectData;
                m_projectTemplate = m_projectData.ValuesDictionary.DatabaseObject;
                RuntimeServices = runtimeServicesFactory?.Invoke(this);
                foreach (ValuesDictionary item in from x in projectData.ValuesDictionary.Values
                                                  select x as ValuesDictionary
                    into x
                                                  where x != null && x.DatabaseObject != null && x.DatabaseObject.Type == gameDatabase.MemberSubsystemTemplateType
                                                  select x) {
                    bool value = item.GetValue<bool>("IsOptional");
                    string value2 = item.GetValue<string>("Class");
                    Type type = gameDatabase.ResolveTemplateType(value2, false, !value);
                    if (type != null) {
                        object obj = gameDatabase.CreateTemplateInstance(value2, type);
                        if (obj is not Subsystem subsystem) {
                            throw new InvalidOperationException(
                                $"Type \"{value2}\" cannot be used as a subsystem because it does not inherit from Subsystem class."
                            );
                        }
                        subsystem.Initialize(this, item);
                        RegisterSubsystem(subsystem);
                    }
                }
                List<Entity> entities = new();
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
            catch (Exception e) {
                try {
                    Log.Error($"Loading World Failed!\n{e}");
                }
                catch {
                    // ignored
                }
                try {
                    Dispose();
                }
                catch (Exception e2) {
                    Log.Error(e2);
                }
                throw;
            }
        }

        internal void NotifyEntityComponentsInitialized(Entity entity, List<KeyValuePair<int, Component>> components) =>
            EntityComponentsInitialized?.Invoke(entity, components);

        public void RegisterSubsystem(Subsystem subsystem) {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            ArgumentNullException.ThrowIfNull(subsystem);
            if ((subsystem.Project != null && subsystem.Project != this) || m_subsystems.Contains(subsystem)) {
                throw new InvalidOperationException("子系统已经注册到项目。");
            }
            string name = subsystem.ValuesDictionary?.DatabaseObject?.Name;
            if (name != null) {
                m_subsystemsByName.Add(name, subsystem);
            }
            subsystem.m_project = this;
            m_subsystems.Add(subsystem);
            InvalidateSubsystemViews();
        }

        public void MoveSubsystem(Subsystem subsystem, int index) {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, m_subsystems.Count);
            int previousIndex = m_subsystems.IndexOf(subsystem);
            if (previousIndex < 0) {
                throw new InvalidOperationException("子系统未注册到此项目。");
            }
            if (previousIndex != index) {
                m_subsystems.RemoveAt(previousIndex);
                m_subsystems.Insert(index, subsystem);
                InvalidateSubsystemViews();
            }
        }

        void InvalidateSubsystemViews() {
            m_subsystemsView = null;
            m_subsystemsByType.Clear();
        }

        public virtual Subsystem FindSubsystem(Type type, string name, bool throwOnError) {
            if (name == null) {
                ReadOnlyCollection<Subsystem> matches = GetSubsystemsOfType(type);
                if (matches.Count > 0) {
                    return matches[0];
                }
            }
            else if (m_subsystemsByName.TryGetValue(name, out Subsystem subsystem) && type.IsInstanceOfType(subsystem)) {
                return subsystem;
            }
            if (throwOnError) {
                if (name != null) {
                    throw new Exception($"Required subsystem {type.FullName} with name \"{name}\" does not exist in project.");
                }
                throw new Exception($"Required subsystem {type.FullName} does not exist in project.");
            }
            return null;
        }

        public virtual Subsystem FindSubsystem(string name, bool throwOnError) {
            if (throwOnError) {
                if (string.IsNullOrEmpty(name)) {
                    throw new ArgumentNullException(nameof(name));
                }
            }
            if (name != null && m_subsystemsByName.TryGetValue(name, out Subsystem subsystem)) {
                return subsystem;
            }
            if (throwOnError) {
                throw new Exception($"Required subsystem with name \"{name}\" does not exist in project.");
            }
            return null;
        }

        public virtual T FindSubsystem<T>() where T : class => FindSubsystem(typeof(T), null, false) as T;

        public virtual T FindSubsystem<T>(bool throwOnError) where T : class => FindSubsystem(typeof(T), null, throwOnError) as T;

        public virtual T FindSubsystem<T>(string name, bool throwOnError) where T : class => FindSubsystem(typeof(T), name, throwOnError) as T;

        public virtual IEnumerable<Subsystem> FindSubsystems(Type type) => GetSubsystemsOfType(type);

        ReadOnlyCollection<Subsystem> GetSubsystemsOfType(Type type) {
            if (!m_subsystemsByType.TryGetValue(type, out ReadOnlyCollection<Subsystem> matches)) {
                matches = Array.AsReadOnly(m_subsystems.Where(type.IsInstanceOfType).ToArray());
                m_subsystemsByType.Add(type, matches);
            }
            return matches;
        }

        public virtual IEnumerable<T> FindSubsystems<T>() where T : class {
            foreach (Subsystem subsystem in GetSubsystemsOfType(typeof(T))) {
                yield return (T)(object)subsystem;
            }
        }

        public virtual Entity FindEntity(int EntityID) => m_entitiesById.GetValueOrDefault(EntityID);

        public virtual bool FindEntity(int EntityID, Action<Entity> action = null) {
            Entity entity = FindEntity(EntityID);
            if (entity == null) {
                return false;
            }
            action?.Invoke(entity);
            return true;
        }

        public virtual Entity CreateEntity(ValuesDictionary valuesDictionary, int entityId = 0) {
            try {
                Entity entity = new(this, valuesDictionary, entityId);
                IdToEntityMap idToEntityMap = new([]);
                entity.InternalLoadEntity(valuesDictionary, idToEntityMap);
                return entity;
            }
            catch (Exception innerException) {
                throw new Exception($"Error creating entity from template \"{valuesDictionary.DatabaseObject.Name}\".", innerException);
            }
        }

        public virtual void AddEntity(Entity entity) {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            if (entity.Project != this) {
                throw new Exception("Entity does not belong to this project.");
            }
            ObjectDisposedException.ThrowIf(entity.State == Entity.ProjectState.Disposed, entity);
            if (entity.State != Entity.ProjectState.Detached) {
                return;
            }

            EnsureEntityHasUniqueId(entity);
            int id = entity.Id;
            m_reservedEntityIds.Add(id);
            entity.State = Entity.ProjectState.Attaching;
            try {
                BeforeEntityAdded?.Invoke(this, new EntityAddRemoveEventArgs(entity));
                ObjectDisposedException.ThrowIf(m_disposed, this);
                m_entitiesById.Add(id, entity);
                if (id >= NextEntityID) {
                    NextEntityID = NextUnusedCandidate(id);
                }
                entity.AttachmentVersion++;
                entity.State = Entity.ProjectState.Attached;
            }
            finally {
                m_reservedEntityIds.Remove(id);
                if (entity.State == Entity.ProjectState.Attaching) {
                    entity.State = Entity.ProjectState.Detached;
                }
            }
            if (!PostponeFireEntityAddedEvents) {
                FireEntityAddedEvents(entity);
            }
        }

        private void EnsureEntityHasUniqueId(Entity entity) {
            if (entity.Id == 0) {
                entity.Id = AllocateEntityId();
                return;
            }

            if (!IsEntityIdTaken(entity.Id)) {
                return;
            }

            int oldId = entity.Id;
            Entity existingEntity = FindEntity(oldId);
            entity.Id = AllocateEntityId();
            Log.Warning(
                "Entity ID collision while adding entity. Reassigned ID {0} -> {1}. EntityTemplate={2}, ExistingTemplate={3}.",
                oldId,
                entity.Id,
                entity.ValuesDictionary?.DatabaseObject?.Name ?? "unknown",
                existingEntity?.ValuesDictionary?.DatabaseObject?.Name ?? "unknown");
        }

        private int AllocateEntityId() {
            int start = Math.Max(1, NextEntityID);
            int id = start;
            while (IsEntityIdTaken(id)) {
                id = NextUnusedCandidate(id);
                if (id == start) {
                    throw new InvalidOperationException("项目没有可用的实体 ID。");
                }
            }
            NextEntityID = NextUnusedCandidate(id);
            return id;
        }

        bool IsEntityIdTaken(int id) => m_entitiesById.ContainsKey(id) || m_reservedEntityIds.Contains(id);

        static int NextUnusedCandidate(int id) => id == int.MaxValue ? 1 : id + 1;

        public virtual void RemoveEntity(Entity entity, bool disposeEntity) {
            if (entity.Project != this) {
                throw new Exception("Entity does not belong to this project.");
            }
            if (entity.IsAddedToProject) {
                m_entitiesById.Remove(entity.Id);
                entity.State = Entity.ProjectState.Removing;
                try {
                    FireEntityRemovedEvents(entity);
                }
                finally {
                    entity.State = Entity.ProjectState.Detached;
                    if (disposeEntity) {
                        entity.Dispose();
                    }
                }
            }
        }

        public virtual void AddEntities(IEnumerable<Entity> entities) {
            foreach (Entity entity in entities) {
                AddEntity(entity);
            }
        }

        public virtual void RemoveEntities(IEnumerable<Entity> entities, bool disposeEntities) {
            foreach (Entity entity in entities.ToArray()) {
                RemoveEntity(entity, disposeEntities);
            }
        }

        public virtual List<Entity> InitializeEntities(EntityDataList entityDataList) {
            List<Entity> list = new(entityDataList.EntitiesData.Count);
            Dictionary<int, Entity> dictionary = [];
            foreach (EntityData entitiesDatum in entityDataList.EntitiesData) {
                try {
                    Entity entity = new(this, entitiesDatum.ValuesDictionary, entitiesDatum.Id);
                    list.Add(entity);
                    if (entitiesDatum.Id != 0) {
                        if (dictionary.ContainsKey(entitiesDatum.Id)) {
                            Log.Warning($"Multiple Entities use the same ID{entitiesDatum.Id}");
                        }
                        dictionary[entitiesDatum.Id] = entity;
                    }
                }
                catch (Exception innerException) {
                    throw new Exception(
                        $"Error creating entity from template \"{entitiesDatum.ValuesDictionary.DatabaseObject.Name}\".",
                        innerException
                    );
                }
            }
            return list;
        }

        public virtual void LoadEntityData(EntityDataList entityDataList, List<Entity> entityList) {
            int num = 0;
            if (entityDataList?.EntitiesData != null) {
                foreach (EntityData entitiesDatum2 in entityDataList.EntitiesData) {
                    entityList[num].InternalLoadEntity(entitiesDatum2.ValuesDictionary, null);
                    num++;
                }
            }
        }

        public virtual void LoadEntities(EntityDataList entityDataList, List<Entity> entityList) {
            LoadEntityData(entityDataList, entityList);
            foreach (Entity entity in Entities.ToArray()) {
                if (entity.IsAddedToProject) {
                    FireEntityAddedEvents(entity);
                }
            }
            PostponeFireEntityAddedEvents = false;
        }

        public virtual EntityDataList SaveEntities(IEnumerable<Entity> entities) {
            IEnumerable<Entity> enumerable = entities as Entity[] ?? entities.ToArray();
            Dictionary<Entity, bool> dictionary = DetermineNotOwnedEntities(enumerable);
            int num = 1;
            Dictionary<Entity, int> dictionary2 = [];
            EntityToIdMap entityToIdMap = new(dictionary2);
            foreach (Entity key in dictionary.Keys) {
                dictionary2.Add(key, num);
                num++;
            }
            EntityDataList entityDataList = new() { EntitiesData = new List<EntityData>(dictionary.Keys.Count), Entities = enumerable.ToList() };
            foreach (Entity key2 in enumerable) {
                EntityData entityData = new() { Id = key2.Id, ValuesDictionary = [] };
                entityData.ValuesDictionary.DatabaseObject = key2.ValuesDictionary.DatabaseObject;
                key2.InternalSaveEntity(entityData.ValuesDictionary, entityToIdMap);
                entityDataList.EntitiesData.Add(entityData);
            }
            return entityDataList;
        }

        public virtual ProjectData Save() {
            ProjectData projectData = new() { ValuesDictionary = [] };
            projectData.ValuesDictionary.DatabaseObject = ProjectTemplate;
            foreach (Subsystem subsystem in Subsystems) {
                ValuesDictionary valuesDictionary = [];
                subsystem.Save(valuesDictionary);
                if (valuesDictionary.Count > 0) {
                    projectData.ValuesDictionary.SetValue(subsystem.ValuesDictionary.DatabaseObject.Name, valuesDictionary);
                }
            }
            projectData.NextEntityID = NextEntityID;
            projectData.EntityDataList = SaveEntities(Entities.OrderBy(entity => entity.Id));
            return projectData;
        }

        public virtual void Dispose() {
            if (m_disposed) {
                return;
            }
            m_disposed = true;
            Entity[] entities = m_entitiesById.Values.ToArray();
            m_entitiesById.Clear();
            foreach (Entity entity in entities) {
                entity.State = Entity.ProjectState.Detached;
            }
            List<Exception> errors = null;
            foreach (Entity entity in entities) {
                try {
                    entity.DisposeInternal();
                }
                catch (Exception error) {
                    (errors ??= []).Add(error);
                }
            }
            foreach (Subsystem subsystem in Subsystems) {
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

        public virtual void FireEntityAddedEvents(Entity entity) {
            long version = entity.AttachmentVersion;
            foreach (Component component in entity.Components) {
                if (!IsCurrentAttachment()) {
                    return;
                }
                component.OnEntityAdded();
            }
            foreach (Subsystem subsystem in Subsystems) {
                if (!IsCurrentAttachment()) {
                    return;
                }
                subsystem.OnEntityAdded(entity);
            }
            if (IsCurrentAttachment()) {
                EntityAdded?.Invoke(this, new EntityAddRemoveEventArgs(entity));
            }
            if (IsCurrentAttachment()) {
                entity.FireEntityAddedEvent();
            }

            bool IsCurrentAttachment() => entity.IsAddedToProject && entity.AttachmentVersion == version;
        }

        public virtual void FireEntityRemovedEvents(Entity entity) {
            foreach (Component component in entity.Components) {
                component.OnEntityRemoved();
            }
            foreach (Subsystem subsystem in Subsystems) {
                subsystem.OnEntityRemoved(entity);
            }
            EntityRemoved?.Invoke(this, new EntityAddRemoveEventArgs(entity));
            entity.FireEntityRemovedEvent();
        }

        public static Dictionary<Entity, bool> DetermineNotOwnedEntities(IEnumerable<Entity> entities) {
            Dictionary<Entity, bool> roots = [];
            List<Entity> pending = null;
            foreach (Entity entity in entities) {
                roots.Add(entity, true);
                List<Entity> owned = entity.InternalGetOwnedEntities();
                if (owned != null) {
                    (pending ??= []).AddRange(owned);
                }
            }
            if (pending == null) {
                return roots;
            }

            // 根实体已经展开过，拥有关系中的环与重复边都无需重复展开。
            HashSet<Entity> expanded = new(roots.Keys);
            for (int index = 0; index < pending.Count; index++) {
                Entity entity = pending[index];
                roots.Remove(entity);
                if (expanded.Add(entity) && entity.InternalGetOwnedEntities() is { } owned) {
                    pending.AddRange(owned);
                }
            }
            return roots;
        }

        public virtual List<Entity> InitializeAndLoadEntities(EntityDataList entityDataList) {
            List<Entity> entities = [];
            if (entityDataList != null) {
                entities = InitializeEntities(entityDataList);
            }
            LoadEntityData(entityDataList, entities);
            return entities;
        }

        public virtual void AttachEntities(IEnumerable<Entity> entities, bool fireAddedEvents) {
            bool previousPostpone = PostponeFireEntityAddedEvents;
            List<Entity> added = fireAddedEvents ? [] : null;
            ExceptionDispatchInfo attachmentFailure = null;
            if (fireAddedEvents) {
                PostponeFireEntityAddedEvents = true;
            }
            try {
                foreach (Entity entity in entities) {
                    bool wasDetached = added != null && entity is { IsAddedToProject: false };
                    AddEntity(entity);
                    if (wasDetached && entity.IsAddedToProject) {
                        added.Add(entity);
                    }
                }
            }
            catch (Exception exception) {
                attachmentFailure = ExceptionDispatchInfo.Capture(exception);
            }
            finally {
                PostponeFireEntityAddedEvents = previousPostpone;
            }

            // 已注册的前缀仍属于项目，后续实体添加失败时也需要通知它们。
            if (added != null) {
                try {
                    foreach (Entity entity in added) {
                        if (entity.IsAddedToProject) {
                            FireEntityAddedEvents(entity);
                        }
                    }
                }
                catch (Exception notificationFailure) when (attachmentFailure != null) {
                    throw new AggregateException(attachmentFailure.SourceException, notificationFailure);
                }
            }
            attachmentFailure?.Throw();
        }
    }
}
