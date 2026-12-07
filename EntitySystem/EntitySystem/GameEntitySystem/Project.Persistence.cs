using System;
using System.Collections.Generic;
using System.Linq;
using Engine;
using TemplatesDatabase;

namespace GameEntitySystem;

public partial class Project {
    public virtual List<Entity> InitializeEntities(EntityDataList entityDataList) {
        ObjectDisposedException.ThrowIf(m_disposed, this);
        List<Entity> entities = new(entityDataList.EntitiesData.Count);
        HashSet<int> ids = [];
        try {
            foreach (EntityData data in entityDataList.EntitiesData) {
                try {
                    entities.Add(new Entity(this, data.ValuesDictionary, data.Id));
                }
                catch (Exception error) {
                    throw EntityCreationFailed(data.ValuesDictionary, error);
                }
                if (data.Id != 0 && !ids.Add(data.Id)) {
                    Log.Warning($"Multiple Entities use the same ID {data.Id}.");
                }
            }
            return entities;
        }
        catch (Exception loadError) {
            List<Exception> errors = [loadError];
            DisposeDetachedEntities(entities, errors);
            if (errors.Count > 1) {
                throw new AggregateException(errors);
            }
            throw;
        }
    }

    static Exception EntityCreationFailed(ValuesDictionary values, Exception error) =>
        new InvalidOperationException($"Error creating entity from template \"{values?.DatabaseObject?.Name}\".", error);

    static void DisposeDetachedEntities(List<Entity> entities, List<Exception> errors) {
        foreach (Entity entity in entities) {
            if (entity.State != Entity.ProjectState.Detached) {
                continue;
            }
            try {
                entity.DisposeInternal();
            }
            catch (Exception cleanupError) {
                errors.Add(cleanupError);
            }
        }
    }

    public virtual void LoadEntityData(EntityDataList entityDataList, List<Entity> entityList) {
        if (entityDataList?.EntitiesData is not { } entries) {
            return;
        }
        if (entityList.Count != entries.Count) {
            throw new ArgumentException("待加载实体数量与保存数据不一致。", nameof(entityList));
        }
        for (int index = 0; index < entries.Count; index++) {
            entityList[index].InternalLoadEntity(entries[index].ValuesDictionary, null);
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
        Entity[] snapshot = entities as Entity[] ?? entities.ToArray();
        Dictionary<Entity, bool> roots = DetermineNotOwnedEntities(snapshot);
        Dictionary<Entity, int> ids = new(roots.Count);
        int nextId = 1;
        foreach (Entity entity in roots.Keys) {
            ids.Add(entity, nextId++);
        }
        EntityToIdMap map = new(ids);
        EntityDataList result = new() { EntitiesData = new List<EntityData>(snapshot.Length), Entities = [..snapshot] };
        foreach (Entity entity in snapshot) {
            ValuesDictionary values = new() { DatabaseObject = entity.ValuesDictionary.DatabaseObject };
            entity.InternalSaveEntity(values, map);
            result.EntitiesData.Add(new EntityData { Id = entity.Id, ValuesDictionary = values });
        }
        return result;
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
        List<Entity> entities = entityDataList == null ? [] : InitializeEntities(entityDataList);
        try {
            LoadEntityData(entityDataList, entities);
            return entities;
        }
        catch (Exception loadError) {
            List<Exception> errors = [loadError];
            DisposeDetachedEntities(entities, errors);
            if (errors.Count > 1) {
                throw new AggregateException(errors);
            }
            throw;
        }
    }
}
