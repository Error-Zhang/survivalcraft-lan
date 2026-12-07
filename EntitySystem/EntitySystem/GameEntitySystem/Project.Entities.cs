using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using Engine;
using TemplatesDatabase;

namespace GameEntitySystem;

public partial class Project {
    readonly Dictionary<int, Entity> m_entitiesById = [];
    readonly HashSet<int> m_reservedEntityIds = [];
    public IReadOnlyCollection<Entity> Entities => m_entitiesById.Values;
    public int NextEntityID = 1;
    public bool PostponeFireEntityAddedEvents = true;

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
        ObjectDisposedException.ThrowIf(m_disposed, this);
        Entity entity = null;
        try {
            entity = new Entity(this, valuesDictionary, entityId);
            entity.InternalLoadEntity();
            return entity;
        }
        catch (Exception loadError) {
            Exception failure = EntityCreationFailed(valuesDictionary, loadError);
            if (entity == null) {
                throw failure;
            }
            List<Exception> errors = [failure];
            DisposeDetachedEntities([entity], errors);
            throw errors.Count == 1 ? failure : new AggregateException(errors);
        }
    }

    public virtual void AddEntity(Entity entity) {
        ObjectDisposedException.ThrowIf(m_disposed, this);
        if (entity.Project != this) {
            throw new Exception("Entity does not belong to this project.");
        }
        ObjectDisposedException.ThrowIf(entity.State == Entity.ProjectState.Disposed, entity);
        if (entity.IsInitializingComponents) {
            throw new InvalidOperationException("实体组件初始化完成后才能加入项目。");
        }
        if (entity.State != Entity.ProjectState.Detached) {
            return;
        }

        if (m_preparingEntityReplacement) {
            throw new InvalidOperationException("准备替换实体时不能添加实体。");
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
            if (m_preparingEntityReplacement || m_replacingEntities && m_reservedEntityIds.Contains(entity.Id)) {
                throw new InvalidOperationException("实体替换期间不能移除该实体。");
            }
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
