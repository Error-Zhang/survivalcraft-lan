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
            entityList[index].InternalLoadEntity();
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
        List<Entity> snapshot = entities.ToList();
        EntityDataList result = new() { EntitiesData = new List<EntityData>(snapshot.Count), Entities = snapshot };
        foreach (Entity entity in snapshot) {
            ValuesDictionary values = new() { DatabaseObject = entity.ValuesDictionary.DatabaseObject };
            entity.InternalSaveEntity(values);
            result.EntitiesData.Add(new EntityData { Id = entity.Id, ValuesDictionary = values });
        }
        return result;
    }

    public virtual ProjectData Save() {
        ProjectData projectData = SaveSubsystems();
        projectData.EntityDataList = SaveEntities(Entities.OrderBy(entity => entity.Id));
        return projectData;
    }

    public ProjectData SaveSubsystems() {
        ValuesDictionary subsystemValues = new() { DatabaseObject = ProjectTemplate };
        foreach (Subsystem subsystem in Subsystems) {
            ValuesDictionary values = [];
            subsystem.Save(values);
            if (values.Count > 0) {
                subsystemValues.SetValue(subsystem.ValuesDictionary.DatabaseObject.Name, values);
            }
        }
        return new ProjectData { ValuesDictionary = subsystemValues, NextEntityID = NextEntityID };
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
