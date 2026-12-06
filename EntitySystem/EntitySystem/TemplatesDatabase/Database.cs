using System;
using System.Collections.Generic;
using System.Linq;
using Engine;

namespace TemplatesDatabase {
    public class Database {
        public DatabaseObject m_root;

        public ReadOnlyList<DatabaseObjectType> m_databaseObjectTypes;

        public IList<DatabaseObjectType> DatabaseObjectTypes => m_databaseObjectTypes;

        public DatabaseObject Root => m_root;

        public Database(DatabaseObject root, IEnumerable<DatabaseObjectType> databaseObjectTypes) {
            ArgumentNullException.ThrowIfNull(root);
            List<DatabaseObjectType> objectTypes = databaseObjectTypes.ToList();
            if (!objectTypes.Contains(root.Type)) {
                throw new Exception("Database root has invalid database object type.");
            }
            if (root.NestingParent != null) {
                throw new Exception("Database root cannot be nested.");
            }
            m_databaseObjectTypes = new ReadOnlyList<DatabaseObjectType>(objectTypes);
            List<DatabaseObject> subtree = ValidateSubtree(root, null, this);
            m_root = root;
            SetSubtreeDatabase(root, subtree, this);
        }

        public DatabaseObjectType FindDatabaseObjectType(string name, bool throwIfNotFound) {
            foreach (DatabaseObjectType databaseObjectType in m_databaseObjectTypes) {
                if (databaseObjectType.Name == name) {
                    return databaseObjectType;
                }
            }
            if (throwIfNotFound) {
                throw new Exception($"Required database object type \"{name}\" not found.");
            }
            return null;
        }

        public DatabaseObject FindDatabaseObject(string name, DatabaseObjectType type, bool throwIfNotFound) =>
            Root.FindExplicitNestedChild(name, type, true, throwIfNotFound);

        public void FindUsedValueTypes(List<Type> typesList) {
            foreach (DatabaseObject explicitNestingChild in Root.GetExplicitNestingChildren(null, false)) {
                if (explicitNestingChild.Value != null
                    && !typesList.Contains(explicitNestingChild.Value.GetType())) {
                    typesList.Add(explicitNestingChild.Value.GetType());
                }
            }
        }

        internal static List<DatabaseObject> ValidateSubtree(DatabaseObject root, Database source, Database destination) {
            ValidateObject(root);
            if (root.m_nestingChildren is not { Count: > 0 }) {
                return null;
            }

            // 发布前验证整个子树，确保一个无效节点不会留下局部修改。
            List<DatabaseObject> nodes = [root];
            HashSet<DatabaseObject> visited = new(ReferenceEqualityComparer.Instance) { root };
            for (int i = 0; i < nodes.Count; i++) {
                DatabaseObject parent = nodes[i];
                if (parent.m_nestingChildren == null) {
                    continue;
                }
                foreach (DatabaseObject child in parent.m_nestingChildren) {
                    if (child?.NestingParent != parent || !visited.Add(child)) {
                        throw new InvalidOperationException($"Database object \"{parent.Name}\" has an invalid nesting child.");
                    }
                    ValidateObject(child);
                    nodes.Add(child);
                }
            }
            return nodes;

            void ValidateObject(DatabaseObject node) {
                if (!ReferenceEquals(node.Database, source)) {
                    throw new InvalidOperationException($"Database object \"{node.Name}\" has inconsistent database ownership.");
                }
                if (destination != null && !destination.m_databaseObjectTypes.Contains(node.Type)) {
                    throw new InvalidOperationException($"Database object type \"{node.Type.Name}\" is not supported by the database.");
                }
            }
        }

        internal static void SetSubtreeDatabase(DatabaseObject root, List<DatabaseObject> subtree, Database database) {
            if (subtree == null) {
                root.m_database = database;
                return;
            }
            foreach (DatabaseObject node in subtree) {
                node.m_database = database;
            }
        }
    }
}
