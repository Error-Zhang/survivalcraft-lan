using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using TemplatesDatabase;

namespace GameEntitySystem;

public partial class Project {
    bool m_replacingEntities;
    bool m_preparingEntityReplacement;

    public bool IsReplacingEntities => m_replacingEntities;

    public void ReplaceEntities(EntityDataList data) {
        ObjectDisposedException.ThrowIf(m_disposed, this);
        ArgumentNullException.ThrowIfNull(data);
        if (m_replacingEntities) {
            throw new InvalidOperationException("不能从实体替换回调发起另一批替换。");
        }
        if (data.EntitiesData is not { } entries) {
            throw new ArgumentException("实体替换批次缺少记录。", nameof(data));
        }
        if (entries.Count == 0) {
            return;
        }

        HashSet<int> ids = new(entries.Count);
        (int Id, ValuesDictionary Values)[] rows = new (int, ValuesDictionary)[entries.Count];
        Entity[] previous = new Entity[entries.Count];
        int newCount = 0;
        for (int index = 0; index < rows.Length; index++) {
            EntityData entry = entries[index];
            if (entry == null || entry.Id <= 0) {
                throw new ArgumentException($"实体替换批次第 {index + 1} 项需要正数 ID。", nameof(data));
            }
            if (!ids.Add(entry.Id)) {
                throw new ArgumentException($"实体替换批次包含重复 ID {entry.Id}。", nameof(data));
            }
            if (m_reservedEntityIds.Contains(entry.Id)) {
                throw new InvalidOperationException($"实体 ID {entry.Id} 已被正在处理的操作保留。");
            }
            rows[index] = (entry.Id, entry.ValuesDictionary);
            if (!m_entitiesById.TryGetValue(entry.Id, out previous[index])) {
                newCount++;
            }
        }

        List<Entity> candidates = new(rows.Length);
        List<Exception> errors = [];
        int previousNextId = NextEntityID;
        m_replacingEntities = true;
        try {
            m_reservedEntityIds.UnionWith(ids);
            m_preparingEntityReplacement = true;
            try {
                PrepareEntityReplacement(rows, candidates);
                m_entitiesById.EnsureCapacity(checked(m_entitiesById.Count + newCount));
            }
            catch (Exception error) {
                errors.Add(error);
                foreach (Entity entity in candidates) {
                    entity.State = Entity.ProjectState.Detached;
                }
                DisposeDetachedEntities(candidates, errors);
                NextEntityID = previousNextId;
                if (errors.Count > 1) {
                    throw new AggregateException(errors);
                }
                throw;
            }
            finally {
                m_preparingEntityReplacement = false;
            }

            // 发布期间没有回调，随后所有监听方都能看到完整的新索引。
            NextEntityID = previousNextId;
            for (int index = 0; index < candidates.Count; index++) {
                Entity candidate = candidates[index];
                if (previous[index] is Entity outgoing) {
                    outgoing.State = Entity.ProjectState.Removing;
                }
                m_entitiesById[candidate.Id] = candidate;
                candidate.AttachmentVersion++;
                candidate.State = Entity.ProjectState.Attached;
                if (candidate.Id >= NextEntityID) {
                    NextEntityID = NextUnusedCandidate(candidate.Id);
                }
            }

            foreach (Entity outgoing in previous) {
                if (outgoing == null) {
                    continue;
                }
                NotifyEntityReplacement(outgoing, added: false, errors);
                outgoing.State = Entity.ProjectState.Detached;
                try {
                    outgoing.DisposeInternal();
                }
                catch (Exception error) {
                    errors.Add(error);
                }
            }
            foreach (Entity candidate in candidates) {
                NotifyEntityReplacement(candidate, added: true, errors);
            }
        }
        finally {
            m_reservedEntityIds.ExceptWith(ids);
            m_replacingEntities = false;
        }

        if (errors.Count == 1) {
            ExceptionDispatchInfo.Throw(errors[0]);
        }
        if (errors.Count > 1) {
            throw new AggregateException(errors);
        }
    }

    void PrepareEntityReplacement((int Id, ValuesDictionary Values)[] rows, List<Entity> candidates) {
        foreach ((int id, ValuesDictionary values) in rows) {
            try {
                Entity candidate = new(this, values, id) { State = Entity.ProjectState.Attaching };
                candidates.Add(candidate);
            }
            catch (Exception error) {
                throw EntityCreationFailed(values, error);
            }
        }
        foreach (Entity candidate in candidates) {
            candidate.InternalLoadEntity();
        }
        foreach (Entity candidate in candidates) {
            BeforeEntityAdded?.Invoke(this, new EntityAddRemoveEventArgs(candidate));
        }
    }

    void NotifyEntityReplacement(Entity entity, bool added, List<Exception> errors) {
        foreach (Component component in entity.Components.ToArray()) {
            try {
                if (added) {
                    component.OnEntityAdded();
                }
                else {
                    component.OnEntityRemoved();
                }
            }
            catch (Exception error) {
                errors.Add(error);
            }
        }
        foreach (Subsystem subsystem in Subsystems) {
            try {
                if (added) {
                    subsystem.OnEntityAdded(entity);
                }
                else {
                    subsystem.OnEntityRemoved(entity);
                }
            }
            catch (Exception error) {
                errors.Add(error);
            }
        }
        EntityAddRemoveEventArgs args = new(entity);
        foreach (EventHandler<EntityAddRemoveEventArgs> handler in Delegate.EnumerateInvocationList(added ? EntityAdded : EntityRemoved)) {
            try {
                handler(this, args);
            }
            catch (Exception error) {
                errors.Add(error);
            }
        }
        entity.NotifyReplacement(added, errors);
    }
}