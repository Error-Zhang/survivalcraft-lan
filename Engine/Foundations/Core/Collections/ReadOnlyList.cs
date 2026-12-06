namespace Engine;

public readonly struct ReadOnlyList<T> : IList<T>, IReadOnlyList<T> {
    public struct Enumerator : IEnumerator<T> {
        readonly IList<T> m_list;
        int m_index;
        bool m_finished;

        public Enumerator(IList<T> list) {
            ArgumentNullException.ThrowIfNull(list);
            m_list = list;
            m_index = -1;
        }

        public readonly T Current => !m_finished && (uint)m_index < (uint)m_list.Count
            ? m_list[m_index]
            : throw new InvalidOperationException("The enumerator is not positioned on an element.");

        readonly object IEnumerator.Current => Current;

        public bool MoveNext() {
            if (m_finished) {
                return false;
            }
            m_finished = ++m_index >= m_list.Count;
            return !m_finished;
        }

        public void Reset() {
            m_index = -1;
            m_finished = false;
        }

        public readonly void Dispose() { }
    }

    readonly IList<T> m_list;

    IList<T> Items => m_list ?? Array.Empty<T>();

    public static ReadOnlyList<T> Empty => default;

    public T this[int index] {
        get => Items[index];
        set => throw new NotSupportedException("List is readonly.");
    }

    public int Count => m_list?.Count ?? 0;

    public bool IsReadOnly => true;

    public ReadOnlyList(IList<T> list) {
        ArgumentNullException.ThrowIfNull(list);
        m_list = list;
    }

    public Enumerator GetEnumerator() => new(Items);

    public int IndexOf(T item) => Items.IndexOf(item);

    public bool Contains(T item) => Items.Contains(item);

    public void CopyTo(T[] array, int arrayIndex) => Items.CopyTo(array, arrayIndex);

    public void Insert(int index, T item) => throw new NotSupportedException("List is readonly.");

    public void RemoveAt(int index) => throw new NotSupportedException("List is readonly.");

    public void Add(T item) => throw new NotSupportedException("List is readonly.");

    public void Clear() => throw new NotSupportedException("List is readonly.");

    public bool Remove(T item) => throw new NotSupportedException("List is readonly.");

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public T Find(Predicate<T> match) {
        ArgumentNullException.ThrowIfNull(match);
        for (int i = 0; i < Count; i++) {
            T item = m_list[i];
            if (match(item)) {
                return item;
            }
        }
        return default;
    }
}
