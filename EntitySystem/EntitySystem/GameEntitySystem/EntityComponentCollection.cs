using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace GameEntitySystem;

/// <summary>
/// 实体组件的只读视图。
/// </summary>
public sealed class EntityComponentCollection : IReadOnlyList<Component> {
    List<Component> m_items = [];

    public int Count => m_items.Count;

    public Component this[int index] => m_items[index];

    public int IndexOf(Component component) => m_items.IndexOf(component);

    public bool Contains(Component component) => m_items.Contains(component);

    public Component[] ToArray() => m_items.ToArray();

    public Enumerator GetEnumerator() => new(m_items.GetEnumerator());

    IEnumerator<Component> IEnumerable<Component>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public struct Enumerator : IEnumerator<Component> {
        List<Component>.Enumerator m_inner;

        internal Enumerator(List<Component>.Enumerator inner) => m_inner = inner;

        public Component Current => m_inner.Current;

        object IEnumerator.Current => Current;

        public bool MoveNext() => m_inner.MoveNext();

        public void Reset() => ((IEnumerator)m_inner).Reset();

        public void Dispose() => m_inner.Dispose();
    }

    internal void ReplaceContents(List<Component> components) {
        ArgumentNullException.ThrowIfNull(components);
        m_items = components;
    }

    internal void ReplaceContents(IEnumerable<Component> components) {
        ArgumentNullException.ThrowIfNull(components);
        m_items = new List<Component>(components);
    }

    internal void AddForTesting(Component component) => m_items.Add(component);

    internal void ClearForTesting() => m_items.Clear();

    internal bool Remove(Component component) => m_items.Remove(component);

    internal Component[] Snapshot() => m_items.ToArray();
}
