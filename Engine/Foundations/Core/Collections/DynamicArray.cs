using System.Runtime.CompilerServices;

namespace Engine;

public class DynamicArray<T> : IList<T>, IReadOnlyList<T> {
    public struct Enumerator : IEnumerator<T> {
        readonly DynamicArray<T> m_owner;
        readonly int m_version;
        int m_index;

        public Enumerator(DynamicArray<T> array) {
            m_owner = array;
            m_version = array.m_version;
            m_index = -1;
        }

        public readonly T Current {
            get {
                ValidateVersion();
                if ((uint)m_index >= (uint)m_owner.m_count) {
                    throw new InvalidOperationException("The enumerator is not positioned on an element.");
                }
                return m_owner.m_array[m_index];
            }
        }

        readonly object IEnumerator.Current => Current;

        public bool MoveNext() {
            ValidateVersion();
            if (m_index < m_owner.m_count) {
                m_index++;
            }
            return m_index < m_owner.m_count;
        }

        public void Reset() {
            ValidateVersion();
            m_index = -1;
        }

        public readonly void Dispose() { }

        readonly void ValidateVersion() {
            if (m_owner.m_version != m_version) {
                throw new InvalidOperationException("The collection was modified during enumeration.");
            }
        }
    }

    const int MinCapacity = 4;
    T[] m_array = [];
    int m_count;
    int m_version;

    public int Capacity {
        get => m_array.Length;
        set {
            if (value != Capacity) {
                if (value < m_count) {
                    throw new InvalidOperationException("Capacity cannot be made smaller than number of elements.");
                }
                Reallocate(value);
            }
        }
    }

    public int Count {
        get => m_count;
        set {
            if (value == m_count) {
                return;
            }
            if (value < 0) {
                throw new InvalidOperationException("Count cannot be negative.");
            }
            if (value > m_count) {
                EnsureCapacity(value);
            }
            else if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) {
                // 缩小时释放元素引用，扩张仍支持图形批次直接写入预留的缓冲区。
                System.Array.Clear(m_array, value, m_count - value);
            }
            m_count = value;
            m_version++;
        }
    }

    public T this[int index] {
        get {
            ValidateIndex(index);
            return m_array[index];
        }
        set {
            ValidateIndex(index);
            m_array[index] = value;
        }
    }

    public T[] Array => m_array;

    public bool IsReadOnly => false;

    public DynamicArray() { }

    public DynamicArray(int capacity) => Capacity = capacity;

    public DynamicArray(IEnumerable<T> items) => AddRange(items);

    public int IndexOf(T item) => System.Array.IndexOf(m_array, item, 0, m_count);

    public bool Contains(T item) => IndexOf(item) >= 0;

    public void Add(T item) {
        if (m_count == m_array.Length) {
            EnsureCapacity(m_count + 1);
        }
        m_array[m_count++] = item;
        m_version++;
    }

    public void AddRange(IEnumerable<T> items) {
        ArgumentNullException.ThrowIfNull(items);
        switch (items) {
            case T[] array when ReferenceEquals(array, m_array) && m_count > 0:
                // 扩容前复制本数组视图，避免覆写分配器将原缓冲区还给池。
                AppendCollection((T[])array.Clone());
                return;
            case ICollection<T> collection:
                AppendCollection(collection);
                return;
            case IReadOnlyList<T> list:
                AppendList(list);
                return;
        }

        if (items is IReadOnlyCollection<T> readOnlyCollection) {
            EnsureCapacity(checked(m_count + readOnlyCollection.Count));
        }
        else if (items.TryGetNonEnumeratedCount(out int count)) {
            EnsureCapacity(checked(m_count + count));
        }
        foreach (T item in items) {
            Add(item);
        }
    }

    void AppendCollection(ICollection<T> items) {
        int count = items.Count;
        if (count == 0) {
            return;
        }
        int newCount = checked(m_count + count);
        EnsureCapacity(newCount);
        try {
            items.CopyTo(m_array, m_count);
        }
        catch {
            ClearFailedAppend(count);
            throw;
        }
        m_count = newCount;
        m_version++;
    }

    void AppendList(IReadOnlyList<T> items) {
        int count = items.Count;
        if (count == 0) {
            return;
        }
        int newCount = checked(m_count + count);
        EnsureCapacity(newCount);
        try {
            for (int index = 0; index < count; index++) {
                m_array[m_count + index] = items[index];
            }
        }
        catch {
            ClearFailedAppend(count);
            throw;
        }
        m_count = newCount;
        m_version++;
    }

    void ClearFailedAppend(int count) {
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) {
            System.Array.Clear(m_array, m_count, count);
        }
    }

    public bool Remove(T item) {
        int index = IndexOf(item);
        if (index < 0) {
            return false;
        }
        RemoveAt(index);
        return true;
    }

    public void RemoveAt(int index) {
        ValidateIndex(index);
        m_count--;
        if (index < m_count) {
            System.Array.Copy(m_array, index + 1, m_array, index, m_count - index);
        }
        m_array[m_count] = default;
        m_version++;
    }

    public void RemoveAtEnd() => RemoveAt(m_count - 1);

    public int RemoveAll(Predicate<T> match) {
        ArgumentNullException.ThrowIfNull(match);
        int destination = 0;
        while (destination < m_count && !match(m_array[destination])) {
            destination++;
        }
        if (destination == m_count) {
            return 0;
        }

        for (int source = destination + 1; source < m_count; source++) {
            if (!match(m_array[source])) {
                m_array[destination++] = m_array[source];
            }
        }
        int removed = m_count - destination;
        System.Array.Clear(m_array, destination, removed);
        m_count = destination;
        m_version++;
        return removed;
    }

    public void RemoveRange(int index, int count) {
        if (index < 0 || count < 0 || count > m_count - index) {
            throw new IndexOutOfRangeException();
        }
        if (count == 0) {
            return;
        }
        m_count -= count;
        if (index < m_count) {
            System.Array.Copy(m_array, index + count, m_array, index, m_count - index);
        }
        System.Array.Clear(m_array, m_count, count);
        m_version++;
    }

    public void RemoveRange(IEnumerable<T> items) {
        ArgumentNullException.ThrowIfNull(items);
        if (ReferenceEquals(this, items)) {
            Clear();
            return;
        }
        foreach (T item in items) {
            Remove(item);
        }
    }

    public void Insert(int index, T item) {
        if ((uint)index > (uint)m_count) {
            throw new IndexOutOfRangeException();
        }
        EnsureCapacity(m_count + 1);
        if (index < m_count) {
            System.Array.Copy(m_array, index, m_array, index + 1, m_count - index);
        }
        m_array[index] = item;
        m_count++;
        m_version++;
    }

    public void Clear() {
        System.Array.Clear(m_array, 0, m_count);
        m_count = 0;
        m_version++;
    }

    public void Reverse() {
        System.Array.Reverse(m_array, 0, m_count);
        m_version++;
    }

    public void Sort() => Sort(0, m_count);

    public void Sort(Comparison<T> comparison) => Sort(0, m_count, comparison);

    public void Sort(int index, int count) {
        ValidateRange(index, count);
        System.Array.Sort(m_array, index, count);
        m_version++;
    }

    public void Sort(int index, int count, Comparison<T> comparison) {
        ArgumentNullException.ThrowIfNull(comparison);
        ValidateRange(index, count);
        m_array.AsSpan(index, count).Sort(comparison);
        m_version++;
    }

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => new Enumerator(this);

    IEnumerator IEnumerable.GetEnumerator() => new Enumerator(this);

    public void CopyTo(T[] array, int arrayIndex) => System.Array.Copy(m_array, 0, array, arrayIndex, m_count);

    protected virtual T[] Allocate(int capacity) => new T[capacity];

    protected virtual void Free(T[] array) { }

    void EnsureCapacity(int minimum) {
        if (minimum > m_array.Length) {
            if (minimum > System.Array.MaxLength) {
                throw new OutOfMemoryException("The requested collection exceeds the maximum array length.");
            }
            int doubleCapacity = (int)Math.Min((long)m_array.Length * 2, System.Array.MaxLength);
            Reallocate(Math.Max(minimum, Math.Max(doubleCapacity, MinCapacity)));
        }
    }

    void Reallocate(int capacity) {
        T[] previous = m_array;
        T[] replacement = capacity > 0 ? Allocate(capacity) : [];
        System.Array.Copy(previous, replacement, m_count);
        m_array = replacement;
        if (previous.Length > 0) {
            Free(previous);
        }
    }

    void ValidateIndex(int index) {
        if ((uint)index >= (uint)m_count) {
            throw new IndexOutOfRangeException();
        }
    }

    void ValidateRange(int index, int count) {
        if (index < 0 || count < 0 || count > m_count - index) {
            throw new ArgumentOutOfRangeException();
        }
    }
}
