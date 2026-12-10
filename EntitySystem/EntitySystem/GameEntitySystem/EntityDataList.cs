using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Engine;
using TemplatesDatabase;
using XmlUtilities;

namespace GameEntitySystem {
    public class EntityDataList {
        readonly List<EntityData> m_entitiesData = [];
        readonly ReadOnlyCollection<EntityData> m_entitiesDataView;

        readonly List<Entity> m_entities = [];
        readonly ReadOnlyCollection<Entity> m_entitiesView;

        public IReadOnlyList<EntityData> EntitiesData => m_entitiesDataView;

        public IReadOnlyList<Entity> Entities => m_entitiesView;

        public EntityDataList() {
            m_entitiesDataView = m_entitiesData.AsReadOnly();
            m_entitiesView = m_entities.AsReadOnly();
        }

        public EntityDataList(IEnumerable<EntityData> entitiesData, IEnumerable<Entity> entities = null) : this() {
            ArgumentNullException.ThrowIfNull(entitiesData);
            m_entitiesData.AddRange(entitiesData);
            if (entities != null) {
                m_entities.AddRange(entities);
            }
        }

        public void AddEntityData(EntityData entityData) {
            ArgumentNullException.ThrowIfNull(entityData);
            m_entitiesData.Add(entityData);
        }

        public int RemoveEntityDataWhere(Predicate<EntityData> predicate) {
            ArgumentNullException.ThrowIfNull(predicate);
            return m_entitiesData.RemoveAll(predicate);
        }

        public EntityDataList(GameDatabase gameDatabase, XElement entitiesNode, bool ignoreInvalidEntities) : this() {
            foreach (XElement item in entitiesNode.Elements()) {
                try {
                    AddEntityData(new EntityData(gameDatabase, item));
                }
                catch (Exception ex) {
                    if (!ignoreInvalidEntities) {
                        throw;
                    }
                    Log.Warning("Ignoring invalid entity. Reason: {0}", ex);
                }
            }
        }

        public EntityDataList(GameDatabase gameDatabase, ValuesDictionary valuesDictionary, bool ignoreInvalidEntities) : this() {
            foreach ((string key, object item) in valuesDictionary) {
                try {
                    if (item is not ValuesDictionary entityValues) {
                        throw new InvalidDataException($"实体 \"{key}\" 缺少值字典。");
                    }
                    AddEntityData(new EntityData(gameDatabase, entityValues));
                }
                catch (Exception ex) {
                    if (!ignoreInvalidEntities) {
                        throw;
                    }
                    Log.Warning("Ignoring invalid entity. Reason: {0}", ex);
                }
            }
        }

        public void Save(XElement entitiesNode, int nextEntityID) {
            XmlUtils.SetAttributeValue(entitiesNode, "NextID", nextEntityID);
            //Log.Information("Save NextEntityID: " + nextEntityID);
            foreach (EntityData entitiesDatum in EntitiesData) {
                XElement entityNode = XmlUtils.AddElement(entitiesNode, "Entity");
                entitiesDatum.Save(entityNode);
            }
        }

        public void Save(ValuesDictionary valuesDictionary) {
            int i = 1;
            foreach (EntityData entitiesDatum in EntitiesData) {
                ValuesDictionary dict = new ValuesDictionary();
                valuesDictionary.SetValue(i.ToString(), dict);
                entitiesDatum.Save(dict);
                i++;
            }
        }
    }
}
