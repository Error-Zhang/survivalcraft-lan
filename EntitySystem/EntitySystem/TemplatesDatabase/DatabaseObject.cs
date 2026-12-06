using System;
using System.Collections.Generic;

namespace TemplatesDatabase {
    public class DatabaseObject {
        public Database m_database;

        public DatabaseObjectType m_databaseObjectType;

        public string m_name;

        public object m_value;

#pragma warning disable CS0649
        bool m_readOnly;
#pragma warning restore CS0649

        public DatabaseObject m_explicitInheritanceParent;

        public DatabaseObject m_nestingParent;

        public List<DatabaseObject> m_nestingChildren;

        public Database Database => m_database;

        public DatabaseObjectType Type => m_databaseObjectType;

        public string Name {
            get => m_name;
            set {
                if (m_readOnly) {
                    throw new InvalidOperationException("Cannot change name of a read-only database object.");
                }
                if (value != m_name) {
                    if (value.Length > Type.NameLengthLimit) {
                        throw new InvalidOperationException(
                            $"Name \"{value}\" is too long, maximum name length for database object of type \"{Type.Name}\" is {Type.NameLengthLimit}."
                        );
                    }
                    if (NestingParent != null) {
                        foreach (DatabaseObject explicitNestingChild in NestingParent.GetExplicitNestingChildren(NestingParent == m_database?.Root ? Type : null, true)) {
                            if (explicitNestingChild.Name == value) {
                                throw new InvalidOperationException(
                                    $"Database object \"{explicitNestingChild.Name}\" is already nested in parent database object \"{NestingParent.Name}\"."
                                );
                            }
                        }
                    }
                    m_name = value;
                }
            }
        }

        public object Value {
            get => m_value;
            set {
                if (m_readOnly) {
                    throw new InvalidOperationException("Cannot change value of a read-only database object.");
                }
                if (!Type.SupportsValue) {
                    throw new InvalidOperationException($"Database objects of type \"{Type.Name}\" do not support values.");
                }
                if (value == null) {
                    throw new ArgumentNullException(nameof(value), "Value cannot be null.");
                }
                m_value = value;
            }
        }

        public bool ReadOnly => m_readOnly;

        public DatabaseObject NestingParent {
            get => m_nestingParent;
            set {
                if (m_readOnly) {
                    throw new InvalidOperationException("Cannot change nesting parent of a read-only database object.");
                }
                if (value == m_nestingParent) {
                    return;
                }
                if (value != null) {
                    if (m_database != null
                        && m_database.Root == this) {
                        throw new InvalidOperationException("Root database object cannot be nested.");
                    }
                    if (!Type.AllowedNestingParents.Contains(value.Type)) {
                        throw new InvalidOperationException($"Database object of type {Type.Name} cannot be nested in {value.Type.Name}.");
                    }
                    if (value == this
                        || value.EffectivelyInheritsFrom(this)
                        || EffectivelyInheritsFrom(value)
                        || value.IsNestedIn(this)) {
                        throw new InvalidOperationException(
                            $"Cannot set nesting parent of database object \"{Name}\" to database object \"{value.Name}\" because it would create recursive nesting/inheritance."
                        );
                    }
                    if (value.FindExplicitNestedChild(Name, value == value.m_database?.Root ? Type : null, true, false) != null) {
                        throw new InvalidOperationException(
                            $"Another database object with name \"{Name}\" is already nested in database object \"{value.Name}\"."
                        );
                    }
                }
                List<DatabaseObject> sourceChildren = m_nestingParent?.m_nestingChildren;
                int sourceIndex = sourceChildren?.IndexOf(this) ?? -1;
                if (m_nestingParent != null && sourceIndex < 0) {
                    throw new InvalidOperationException("DatabaseObject internal error: nested DatabaseObject not found in container.");
                }

                Database destinationDatabase = value?.m_database;
                bool changesDatabase = !ReferenceEquals(m_database, destinationDatabase);
                List<DatabaseObject> subtree = changesDatabase
                    ? Database.ValidateSubtree(this, m_database, destinationDatabase)
                    : null;
                List<DatabaseObject> destinationChildren = value?.InternalNestingChildren;
                destinationChildren?.EnsureCapacity(destinationChildren.Count + 1);

                sourceChildren?.RemoveAt(sourceIndex);
                m_nestingParent = value;
                destinationChildren?.Add(this);
                if (changesDatabase) {
                    Database.SetSubtreeDatabase(this, subtree, destinationDatabase);
                }
            }
        }

        public DatabaseObject NestingRoot {
            get {
                DatabaseObject root = this;
                while (root.m_nestingParent != null) {
                    root = root.m_nestingParent;
                }
                return root;
            }
        }

        public DatabaseObject ExplicitInheritanceParent {
            get => m_explicitInheritanceParent;
            set {
                if (m_readOnly) {
                    throw new InvalidOperationException("Cannot change inheritance parent of a read-only database object.");
                }
                if (value == m_explicitInheritanceParent) {
                    return;
                }
                if (value != null) {
                    if (value == this
                        || value.EffectivelyInheritsFrom(this)
                        || value.IsNestedIn(this)
                        || IsNestedIn(value)) {
                        throw new InvalidOperationException(
                            $"Cannot set inheritance parent of database object \"{Name}\" to database object \"{value.Name}\" because it would create recursive nesting/inheritance."
                        );
                    }
                    if (!Type.AllowedInheritanceParents.Contains(value.Type)) {
                        throw new InvalidOperationException($"Database object of type {Type.Name} cannot inherit from {value.Type.Name}.");
                    }
                }
                m_explicitInheritanceParent = value;
            }
        }

        public DatabaseObject ExplicitInheritanceRoot {
            get {
                if (m_explicitInheritanceParent == null) {
                    return this;
                }
                return m_explicitInheritanceParent.ExplicitInheritanceRoot;
            }
        }

        public DatabaseObject ImplicitInheritanceParent {
            get {
                if (NestingParent != null) {
                    return NestingParent.EffectiveInheritanceParent?.FindEffectiveNestedChild(Name, null, true, false);
                }
                return null;
            }
        }

        public DatabaseObject ImplicitInheritanceRoot {
            get {
                DatabaseObject implicitInheritanceParent = ImplicitInheritanceParent;
                if (implicitInheritanceParent == null) {
                    return this;
                }
                return implicitInheritanceParent.ImplicitInheritanceRoot;
            }
        }

        public DatabaseObject EffectiveInheritanceParent {
            get {
                if (m_explicitInheritanceParent == null) {
                    return ImplicitInheritanceParent;
                }
                return m_explicitInheritanceParent;
            }
        }

        public DatabaseObject EffectiveInheritanceRoot {
            get {
                DatabaseObject effectiveInheritanceParent = EffectiveInheritanceParent;
                if (effectiveInheritanceParent == null) {
                    return this;
                }
                return effectiveInheritanceParent.EffectiveInheritanceRoot;
            }
        }

        List<DatabaseObject> InternalNestingChildren {
            get {
                if (m_nestingChildren == null) {
                    m_nestingChildren = [];
                }
                return m_nestingChildren;
            }
        }

        public DatabaseObject(DatabaseObjectType databaseObjectType, string name, object value = null) {
            if (!databaseObjectType.IsInitialized) {
                throw new InvalidOperationException($"InitializeRelations of DatabaseObjectType \"{databaseObjectType.Name}\" not called.");
            }
            m_databaseObjectType = databaseObjectType;
            Name = name;
            if (value != null) {
                Value = value;
            }
        }

        public bool IsNestedIn(DatabaseObject databaseObject) {
            for (DatabaseObject parent = NestingParent; parent != null; parent = parent.NestingParent) {
                if (parent == databaseObject) {
                    return true;
                }
            }
            return false;
        }

        public IEnumerable<DatabaseObject> GetExplicitNestingChildren(DatabaseObjectType type, bool directChildrenOnly) {
            if (m_nestingChildren == null) {
                yield break;
            }
            foreach (DatabaseObject databaseObject in m_nestingChildren) {
                if (type == null
                    || databaseObject.Type == type) {
                    yield return databaseObject;
                }
                if (!directChildrenOnly) {
                    foreach (DatabaseObject explicitNestingChild in databaseObject.GetExplicitNestingChildren(type, false)) {
                        yield return explicitNestingChild;
                    }
                }
            }
        }

        public DatabaseObject FindExplicitNestedChild(string name, DatabaseObjectType type, bool directChildrenOnly, bool throwIfNotFound) {
            foreach (DatabaseObject explicitNestingChild in GetExplicitNestingChildren(type, directChildrenOnly)) {
                if (explicitNestingChild.Name == name) {
                    return explicitNestingChild;
                }
            }
            if (throwIfNotFound) {
                throw new InvalidOperationException($"Required database object \"{name}\" not found in database object \"{Name}\"");
            }
            return null;
        }

        public bool ExplicitlyInheritsFrom(DatabaseObject databaseObject) {
            DatabaseObject explicitInheritanceParent = ExplicitInheritanceParent;
            if (explicitInheritanceParent != null) {
                if (explicitInheritanceParent != databaseObject) {
                    return explicitInheritanceParent.ExplicitlyInheritsFrom(databaseObject);
                }
                return true;
            }
            return false;
        }

        public bool ImplicitlyInheritsFrom(DatabaseObject databaseObject) {
            DatabaseObject implicitInheritanceParent = ImplicitInheritanceParent;
            if (implicitInheritanceParent != null) {
                if (implicitInheritanceParent != databaseObject) {
                    return implicitInheritanceParent.ImplicitlyInheritsFrom(databaseObject);
                }
                return true;
            }
            return false;
        }

        public bool EffectivelyInheritsFrom(DatabaseObject databaseObject) {
            DatabaseObject effectiveInheritanceParent = EffectiveInheritanceParent;
            if (effectiveInheritanceParent != null) {
                if (effectiveInheritanceParent != databaseObject) {
                    return effectiveInheritanceParent.EffectivelyInheritsFrom(databaseObject);
                }
                return true;
            }
            return false;
        }

        public IEnumerable<DatabaseObject> GetEffectiveNestingChildren(DatabaseObjectType type, bool directChildrenOnly) {
            if (directChildrenOnly) {
                foreach (DatabaseObject item in EnumerateEffectiveChildren(type)) {
                    yield return item;
                }
            }
            else {
                foreach (DatabaseObject databaseObject in GetEffectiveNestingChildren(null, true)) {
                    if (type == null
                        || databaseObject.Type == type) {
                        yield return databaseObject;
                    }
                    foreach (DatabaseObject effectiveNestingChild in databaseObject.GetEffectiveNestingChildren(type, false)) {
                        yield return effectiveNestingChild;
                    }
                }
            }
        }

        public DatabaseObject FindEffectiveNestedChild(string name, DatabaseObjectType type, bool directChildrenOnly, bool throwIfNotFound) {
            foreach (DatabaseObject effectiveNestingChild in GetEffectiveNestingChildren(type, directChildrenOnly)) {
                if (effectiveNestingChild.Name == name) {
                    return effectiveNestingChild;
                }
            }
            if (throwIfNotFound) {
                throw new InvalidOperationException($"Required database object \"{name}\" not found in database object \"{Name}\"");
            }
            return null;
        }

        public T GetNestedValue<T>(string name) {
            DatabaseObject databaseObject = FindEffectiveNestedChild(name, Type.NestedValueType, true, true);
            return CastValue<T>(databaseObject);
        }

        public T GetNestedValue<T>(string name, T defaultValue) {
            DatabaseObject databaseObject = FindEffectiveNestedChild(name, Type.NestedValueType, true, false);
            if (databaseObject == null) {
                return defaultValue;
            }
            return CastValue<T>(databaseObject);
        }

        public void SetNestedValue<T>(string name, T value) {
            DatabaseObject databaseObject = FindEffectiveNestedChild(name, Type.NestedValueType, true, false);
            if (databaseObject == null
                || databaseObject.NestingParent != this) {
                new DatabaseObject(Type.NestedValueType, name, value).NestingParent = this;
            }
            else {
                databaseObject.Value = value;
            }
        }

        public override string ToString() {
            if (NestingParent != null) {
                return $"{Name} in {NestingParent}";
            }
            return $"{Name}";
        }

        T CastValue<T>(DatabaseObject databaseObject) {
            if (databaseObject.Value != null
                && !(databaseObject.Value is T)) {
                throw new Exception(
                    $"Database object \"{databaseObject.Name}\" has invalid type \"{databaseObject.Value.GetType().FullName}\", required type is \"{typeof(T).FullName}\"."
                );
            }
            return (T)databaseObject.Value;
        }

        IEnumerable<DatabaseObject> EnumerateEffectiveChildren(DatabaseObjectType type) {
            HashSet<string> names = new(StringComparer.Ordinal);
            for (DatabaseObject node = this; node != null && node.Type.AllowedNestingChildren.Count != 0; node = node.EffectiveInheritanceParent) {
                foreach (DatabaseObject explicitNestingChild in node.GetExplicitNestingChildren(type, true)) {
                    if (names.Add(explicitNestingChild.Name)) {
                        yield return explicitNestingChild;
                    }
                }
            }
        }
    }
}
