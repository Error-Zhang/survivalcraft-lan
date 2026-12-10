using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using TemplatesDatabase;

namespace GameEntitySystem {
    public class Entity : IDisposable {
        internal enum ProjectState {
            Detached,
            Attaching,
            Attached,
            Removing,
            Disposed
        }

        public struct FilteredComponentsEnumerable<T> : IEnumerable<T> where T : class {
            public Entity m_entity;

            public FilteredComponentsEnumerable(Entity entity) => m_entity = entity;

            public FilteredComponentsEnumerator<T> GetEnumerator() => new(m_entity);

            IEnumerator<T> IEnumerable<T>.GetEnumerator() => new FilteredComponentsEnumerator<T>(m_entity);

            IEnumerator IEnumerable.GetEnumerator() => new FilteredComponentsEnumerator<T>(m_entity);
        }

        public struct FilteredComponentsEnumerator<T> : IEnumerator<T> where T : class {
            public Entity m_entity;

            public int m_index;

            public T m_current;

            public T Current => m_current;

            object IEnumerator.Current => m_current;

            public FilteredComponentsEnumerator(Entity entity) {
                m_entity = entity;
                m_index = 0;
                m_current = null;
            }

            public void Dispose() { }

            public bool MoveNext() {
                while (m_index < m_entity.m_components.Count) {
                    if (m_entity.m_components[m_index++] is T val) {
                        m_current = val;
                        return true;
                    }
                }
                m_current = null;
                return false;
            }

            public void Reset() {
                m_index = 0;
                m_current = null;
            }
        }

        internal Project m_project;

        internal ValuesDictionary m_valuesDictionary;

        readonly EntityComponentCollection m_components = new();

        int m_id;

        internal ProjectState State { get; set; }
        internal bool IsInitializingComponents { get; private set; }
        internal long AttachmentVersion { get; set; }

        public Project Project => m_project;

        public ValuesDictionary ValuesDictionary => m_valuesDictionary;

        public bool IsAddedToProject => State == ProjectState.Attached;

        public EntityComponentCollection Components => m_components;

        public event EventHandler EntityAdded;

        public event EventHandler EntityRemoved;

        public int Id {
            get => m_id;
            set {
                if (value != m_id && State != ProjectState.Detached) {
                    throw new InvalidOperationException("实体仅在未挂载时可以变更 ID。");
                }
                m_id = value;
            }
        }

        public Entity() { }

        internal void SetComponentsForTesting(IEnumerable<Component> components) => m_components.ReplaceContents(components);

        internal void AddComponentForTesting(Component component) => m_components.AddForTesting(component);

        internal void ClearComponentsForTesting() => m_components.ClearForTesting();

        public Entity(Project project, ValuesDictionary valuesDictionary, int id) : this(project, valuesDictionary) => Id = id;

        public Entity(Project project, ValuesDictionary valuesDictionary) {
            if (valuesDictionary.DatabaseObject.Type != project.GameDatabase.EntityTemplateType) {
                throw new InvalidOperationException("ValuesDictionary was not created from EntityTemplate.");
            }
            m_project = project;
            m_valuesDictionary = valuesDictionary;
            List<KeyValuePair<int, Component>> entries = [];
            List<Component> components = [];
            List<Component> selected = null;
            HashSet<Component> released = null;
            List<Exception> errors = null;
            EntityComponentInitializationContext initialization = null;
            IsInitializingComponents = true;
            try {
                foreach (ValuesDictionary item in valuesDictionary.Values.OfType<ValuesDictionary>()) {
                    if (item.DatabaseObject?.Type != project.GameDatabase.MemberComponentTemplateType) {
                        continue;
                    }
                    bool isOptional = item.GetValue<bool>("IsOptional");
                    string className = item.GetValue<string>("Class");
                    int loadOrder = item.GetValue<int>("LoadOrder");
                    Type type = project.GameDatabase.ResolveTemplateType(className, false, !isOptional);
                    if (type == null) {
                        continue;
                    }
                    object obj = project.GameDatabase.CreateTemplateInstance(className, type);
                    if (obj is not Component component) {
                        throw new InvalidOperationException($"Type \"{className}\" cannot be used as a component because it does not inherit from Component class.");
                    }
                    // 初始化可能在取得资源后抛错，先登记组件以便回滚。
                    components.Add(component);
                    component.Initialize(this, item);
                    int adjustedLoadOrder = project.GameDatabase.UsesBuiltInLoadOrder(className, type) ? loadOrder : loadOrder + 10000;
                    entries.Add(new KeyValuePair<int, Component>(adjustedLoadOrder, component));
                }

                initialization = new EntityComponentInitializationContext(entries, components);
                project.NotifyEntityComponentsInitialized(this, initialization);
                bool componentsChanged = initialization.HasMutations || components.Count != initialization.Count;
                for (int i = 0; !componentsChanged && i < components.Count; i++) {
                    componentsChanged = !ReferenceEquals(components[i], initialization[i].Value);
                }
                initialization.SortByLoadOrder();
                if (componentsChanged) {
                    // 模组可移除或替换模板组件，被移出的实例由实体释放。
                    selected = initialization.Select(entry => entry.Value).ToList();
                    HashSet<Component> retained = new(selected, ReferenceEqualityComparer.Instance);
                    released = new(ReferenceEqualityComparer.Instance);
                    DisposeComponents(initialization.EnumerateSeenComponents().Where(component => !retained.Contains(component)), released, ref errors);
                    ThrowComponentErrors(errors);
                    m_components.ReplaceContents(selected);
                }
                else {
                    for (int i = 0; i < entries.Count; i++) {
                        components[i] = entries[i].Value;
                    }
                    m_components.ReplaceContents(components);
                }
            }
            catch (Exception error) {
                State = ProjectState.Disposed;
                errors ??= [error];
                released ??= new(ReferenceEqualityComparer.Instance);
                // 失败的钩子可能已经修改列表。模板实例和钩子加入的实例都要释放。
                IEnumerable<Component> cleanupEntries = initialization?.EnumerateSeenComponents()
                    ?? components.Concat(entries.Select(entry => entry.Value));
                Component[] cleanup = cleanupEntries.ToArray();
                DisposeComponents(cleanup, released, ref errors);
                if (errors.Count > 1) {
                    throw new AggregateException(errors);
                }
                throw;
            }
            finally {
                IsInitializingComponents = false;
            }
        }

        public Component FindComponent(Type type, string name, bool throwOnError) {
            foreach (Component component in m_components) {
                if (type.GetTypeInfo().IsAssignableFrom(component.GetType().GetTypeInfo())
                    && (string.IsNullOrEmpty(name) || component.ValuesDictionary.DatabaseObject.Name == name)) {
                    return component;
                }
            }
            if (throwOnError) {
                if (string.IsNullOrEmpty(name)) {
                    throw new Exception($"Required component {type.FullName} does not exist in entity.");
                }
                throw new Exception($"Required component {type.FullName} with name \"{name}\" does not exist in entity.");
            }
            return null;
        }

        public Component FindComponent(string name, bool throwOnError) {
            if (throwOnError) {
                if (string.IsNullOrEmpty(name)) {
                    throw new ArgumentNullException(nameof(name));
                }
            }
            foreach (Component component in m_components) {
                if (component.ValuesDictionary.DatabaseObject.Name == name) {
                    return component;
                }
            }
            if (throwOnError) {
                throw new Exception($"Required component {name} does not exist in entity.");
            }
            return null;
        }

        public T FindComponent<T>() where T : class => FindComponent(typeof(T), null, false) as T;

        public T FindComponent<T>(bool throwOnError) where T : class => FindComponent(typeof(T), null, throwOnError) as T;

        public T FindComponent<T>(string name, bool throwOnError) where T : class => FindComponent(typeof(T), name, throwOnError) as T;

        public void RemoveComponent(Component component) {
            m_components.Remove(component);
        }

        public void ReplaceComponent(Component oldComponent, Component newComponent) {
            if (newComponent.GetType().GetTypeInfo().IsAssignableFrom(oldComponent.GetType().GetTypeInfo())) {
                newComponent.InheritFromComponent(oldComponent);
            }
        }

        public FilteredComponentsEnumerable<T> FindComponents<T>() where T : class => new(this);

        public void Dispose() {
            if (State == ProjectState.Disposed) {
                return;
            }
            if (IsInitializingComponents) {
                throw new InvalidOperationException("实体组件尚在初始化，不能释放实体。");
            }
            if (State != ProjectState.Detached) {
                throw new InvalidOperationException("请先从项目移除实体再释放。");
            }
            State = ProjectState.Disposed;
            if (m_components.Count == 0) {
                return;
            }

            // 组件的释放回调可以修改实体组件列表，按开始释放时的快照处理。
            List<Exception> errors = null;
            DisposeComponents(m_components.ToArray(), new HashSet<Component>(ReferenceEqualityComparer.Instance), ref errors);
            ThrowComponentErrors(errors);
        }

        static void DisposeComponents(IEnumerable<Component> components, HashSet<Component> released, ref List<Exception> errors) {
            foreach (Component component in components) {
                if (component != null && released.Add(component)) {
                    try {
                        component.DisposeInternal();
                    }
                    catch (Exception error) {
                        (errors ??= []).Add(error);
                    }
                }
            }
        }

        static void ThrowComponentErrors(List<Exception> errors) {
            if (errors is { Count: 1 }) {
                ExceptionDispatchInfo.Throw(errors[0]);
            }
            if (errors != null) {
                throw new AggregateException(errors);
            }
        }

        internal void DisposeInternal() {
            GC.SuppressFinalize(this);
            Dispose();
        }

        internal void InternalLoadEntity() {
            foreach (Component component in m_components) {
                try {
                    component.Load(component.ValuesDictionary);
                }
                catch (Exception innerException) {
                    throw new InvalidOperationException($"Error loading component {component.GetType().FullName}.", innerException);
                }
            }
        }

        internal void InternalSaveEntity(ValuesDictionary valuesDictionary) {
            foreach (Component component in Components) {
                ValuesDictionary componentValues = [];
                component.Save(componentValues);
                if (componentValues.Count > 0) {
                    valuesDictionary.SetValue(component.ValuesDictionary.DatabaseObject.Name, componentValues);
                }
            }
        }

        public void FireEntityAddedEvent() {
            EntityAdded?.Invoke(this, EventArgs.Empty);
        }

        public void FireEntityRemovedEvent() {
            EntityRemoved?.Invoke(this, EventArgs.Empty);
        }

        internal void NotifyReplacement(bool added, List<Exception> errors) {
            foreach (EventHandler handler in Delegate.EnumerateInvocationList(added ? EntityAdded : EntityRemoved)) {
                try {
                    handler(this, EventArgs.Empty);
                }
                catch (Exception error) {
                    errors.Add(error);
                }
            }
        }
    }
}
