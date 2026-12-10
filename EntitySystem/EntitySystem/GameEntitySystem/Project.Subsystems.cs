using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TemplatesDatabase;

namespace GameEntitySystem;

public partial class Project {
    readonly List<Subsystem> m_subsystems = [];
    readonly Dictionary<string, Subsystem> m_subsystemsByName = new(StringComparer.Ordinal);
    readonly Dictionary<Type, ReadOnlyCollection<Subsystem>> m_subsystemsByType = [];
    ReadOnlyCollection<Subsystem> m_subsystemsView;
    public ReadOnlyCollection<Subsystem> Subsystems => m_subsystemsView ??= Array.AsReadOnly(m_subsystems.ToArray());

    void RegisterDeclaredSubsystems(GameDatabase database, ValuesDictionary projectValues) {
        foreach (object value in projectValues.Values) {
            if (value is not ValuesDictionary values || values.DatabaseObject?.Type != database.MemberSubsystemTemplateType) {
                continue;
            }
            string className = values.GetValue<string>("Class");
            bool optional = values.GetValue<bool>("IsOptional");
            Type type = database.ResolveTemplateType(className, false, !optional);
            if (type == null) {
                continue;
            }
            if (database.CreateTemplateInstance(className, type) is not Subsystem subsystem) {
                throw new InvalidOperationException($"Type \"{className}\" cannot be used as a subsystem because it does not inherit from Subsystem class.");
            }
            try {
                subsystem.Initialize(this, values);
                RegisterSubsystem(subsystem);
            }
            catch (Exception initializationError) {
                if (!m_subsystems.Contains(subsystem)) {
                    try {
                        subsystem.DisposeInternal();
                    }
                    catch (Exception cleanupError) {
                        throw new AggregateException(initializationError, cleanupError);
                    }
                }
                throw;
            }
        }
    }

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
        subsystem.AttachToProject(this);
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
}
