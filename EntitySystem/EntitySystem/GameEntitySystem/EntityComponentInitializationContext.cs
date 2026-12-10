using System;
using System.Collections;
using System.Collections.Generic;

namespace GameEntitySystem;

/// <summary>
/// 实体组件构造期间的可编辑事务视图。
/// </summary>
public sealed class EntityComponentInitializationContext : IReadOnlyList<KeyValuePair<int, Component>> {
    readonly List<KeyValuePair<int, Component>> m_entries;
    readonly IReadOnlyList<Component> m_initialComponents;
    List<Component> m_seenComponents;

    internal EntityComponentInitializationContext(
        List<KeyValuePair<int, Component>> entries,
        IReadOnlyList<Component> initialComponents
    ) {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(initialComponents);
        m_entries = entries;
        m_initialComponents = initialComponents;
    }

    public int Count => m_entries.Count;

    public KeyValuePair<int, Component> this[int index] {
        get => m_entries[index];
        set {
            TrackComponent(value.Value);
            m_entries[index] = value;
            HasMutations = true;
        }
    }

    public Enumerator GetEnumerator() => new(m_entries.GetEnumerator());

    IEnumerator<KeyValuePair<int, Component>> IEnumerable<KeyValuePair<int, Component>>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator : IEnumerator<KeyValuePair<int, Component>> {
        List<KeyValuePair<int, Component>>.Enumerator m_inner;

        internal Enumerator(List<KeyValuePair<int, Component>>.Enumerator inner) => m_inner = inner;

        public KeyValuePair<int, Component> Current => m_inner.Current;

        object IEnumerator.Current => Current;

        public bool MoveNext() => m_inner.MoveNext();

        public void Reset() => ((IEnumerator)m_inner).Reset();

        public void Dispose() => m_inner.Dispose();
    }

    public int IndexOf(KeyValuePair<int, Component> entry) => m_entries.IndexOf(entry);

    public bool Contains(KeyValuePair<int, Component> entry) => m_entries.Contains(entry);

    public void Add(KeyValuePair<int, Component> entry) {
        TrackComponent(entry.Value);
        m_entries.Add(entry);
        HasMutations = true;
    }

    public void Add(int loadOrder, Component component) => Add(new KeyValuePair<int, Component>(loadOrder, component));

    public void Insert(int index, KeyValuePair<int, Component> entry) {
        TrackComponent(entry.Value);
        m_entries.Insert(index, entry);
        HasMutations = true;
    }

    public bool Remove(KeyValuePair<int, Component> entry) {
        bool removed = m_entries.Remove(entry);
        HasMutations |= removed;
        return removed;
    }

    public void RemoveAt(int index) {
        m_entries.RemoveAt(index);
        HasMutations = true;
    }

    public void Clear() {
        if (m_entries.Count == 0) {
            return;
        }
        m_entries.Clear();
        HasMutations = true;
    }

    internal bool HasMutations { get; private set; }

    internal void SortByLoadOrder() => m_entries.Sort((first, second) => first.Key.CompareTo(second.Key));

    internal IEnumerable<Component> EnumerateSeenComponents() {
        if (m_seenComponents != null) {
            return m_seenComponents;
        }
        return EnumerateInitialAndCurrentComponents();
    }

    IEnumerable<Component> EnumerateInitialAndCurrentComponents() {
        foreach (Component component in m_initialComponents) {
            yield return component;
        }
        foreach (KeyValuePair<int, Component> entry in m_entries) {
            yield return entry.Value;
        }
    }

    void TrackComponent(Component component) {
        m_seenComponents ??= CreateSeenComponentSnapshot();
        m_seenComponents.Add(component);
    }

    List<Component> CreateSeenComponentSnapshot() {
        List<Component> snapshot = new(m_initialComponents.Count + m_entries.Count);
        foreach (Component component in m_initialComponents) {
            snapshot.Add(component);
        }
        foreach (KeyValuePair<int, Component> entry in m_entries) {
            snapshot.Add(entry.Value);
        }
        return snapshot;
    }
}
