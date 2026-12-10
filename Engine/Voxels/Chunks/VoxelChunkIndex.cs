#nullable enable

namespace Engine.Voxels.Chunks;

/// <summary>
/// 以三维区块坐标建立的线性探查索引。
/// </summary>
/// <remarks>
/// 槽位状态单独保存，因此值为 null 也能表示已经加载的全空气区块。
/// 写入由体素世界线程串行执行，读取不需要锁。
/// </remarks>
public sealed class VoxelChunkIndex {
    const int InitialCapacity = 256;
    const byte Empty = 0;
    const byte Occupied = 1;
    const byte Tombstone = 2;

    Point3[] m_coordinates;
    VoxelChunk?[] m_chunks;
    byte[] m_states;
    int m_count;
    int m_usedSlots;

    public VoxelChunkIndex(int capacity = InitialCapacity) {
        if (capacity < 2 || (capacity & (capacity - 1)) != 0) {
            throw new ArgumentOutOfRangeException(nameof(capacity), "索引容量必须是大于 1 的二次幂。");
        }

        m_coordinates = new Point3[capacity];
        m_chunks = new VoxelChunk[capacity];
        m_states = new byte[capacity];
    }

    public int Count => m_count;

    public bool Contains(Point3 coordinates) => FindIndex(coordinates) >= 0;

    public bool TryGet(Point3 coordinates, out VoxelChunk? chunk) {
        int index = FindIndex(coordinates);
        if (index >= 0) {
            chunk = m_chunks[index];
            return true;
        }

        chunk = null;
        return false;
    }

    public bool TryAdd(Point3 coordinates, VoxelChunk? chunk) {
        if (FindIndex(coordinates) >= 0) {
            return false;
        }

        EnsureCapacityForAdd();
        int index = FindInsertionIndex(coordinates, out bool reusesEmptySlot);
        m_coordinates[index] = coordinates;
        m_chunks[index] = chunk;
        m_states[index] = Occupied;
        m_count++;
        if (reusesEmptySlot) {
            m_usedSlots++;
        }
        return true;
    }

    public bool TrySet(Point3 coordinates, VoxelChunk? chunk) {
        int index = FindIndex(coordinates);
        if (index < 0) {
            return false;
        }

        m_chunks[index] = chunk;
        return true;
    }

    public bool TryRemove(Point3 coordinates, out VoxelChunk? chunk) {
        int index = FindIndex(coordinates);
        if (index < 0) {
            chunk = null;
            return false;
        }

        chunk = m_chunks[index];
        m_chunks[index] = null;
        m_states[index] = Tombstone;
        m_count--;
        return true;
    }

    public Enumerator GetEnumerator() => new(m_coordinates, m_chunks, m_states);

    int FindIndex(Point3 coordinates) {
        int mask = m_states.Length - 1;
        int start = GetStartIndex(coordinates, mask);
        int index = start;
        do {
            byte state = m_states[index];
            if (state == Empty) {
                return -1;
            }
            if (state == Occupied && m_coordinates[index] == coordinates) {
                return index;
            }
            index = (index + 1) & mask;
        }
        while (index != start);
        return -1;
    }

    int FindInsertionIndex(Point3 coordinates, out bool reusesEmptySlot) {
        int mask = m_states.Length - 1;
        int start = GetStartIndex(coordinates, mask);
        int firstTombstone = -1;
        int index = start;
        do {
            byte state = m_states[index];
            if (state == Empty) {
                reusesEmptySlot = firstTombstone < 0;
                return firstTombstone >= 0 ? firstTombstone : index;
            }
            if (state == Tombstone && firstTombstone < 0) {
                firstTombstone = index;
            }
            index = (index + 1) & mask;
        }
        while (index != start);

        if (firstTombstone >= 0) {
            reusesEmptySlot = false;
            return firstTombstone;
        }

        throw new InvalidOperationException("体素区块索引没有可用槽位。");
    }

    void EnsureCapacityForAdd() {
        if (m_usedSlots < m_states.Length - m_states.Length / 4) {
            return;
        }

        int newCapacity = m_count >= m_states.Length / 2
            ? checked(m_states.Length * 2)
            : m_states.Length;
        Point3[] oldCoordinates = m_coordinates;
        VoxelChunk?[] oldChunks = m_chunks;
        byte[] oldStates = m_states;
        m_coordinates = new Point3[newCapacity];
        m_chunks = new VoxelChunk[newCapacity];
        m_states = new byte[newCapacity];
        m_usedSlots = 0;
        for (int index = 0; index < oldStates.Length; index++) {
            if (oldStates[index] == Occupied) {
                InsertWithoutResize(oldCoordinates[index], oldChunks[index]);
            }
        }
    }

    void InsertWithoutResize(Point3 coordinates, VoxelChunk? chunk) {
        int mask = m_states.Length - 1;
        int index = GetStartIndex(coordinates, mask);
        while (m_states[index] == Occupied) {
            index = (index + 1) & mask;
        }
        m_coordinates[index] = coordinates;
        m_chunks[index] = chunk;
        m_states[index] = Occupied;
        m_usedSlots++;
    }

    static int GetStartIndex(Point3 coordinates, int mask) {
        uint hash = unchecked(
            (uint)coordinates.X * 0x9E3779B1u
            + (uint)coordinates.Y * 0x85EBCA77u
            + (uint)coordinates.Z * 0xC2B2AE3Du);
        hash ^= hash >> 16;
        return (int)(hash & (uint)mask);
    }

    public struct Enumerator {
        readonly Point3[] m_coordinates;
        readonly VoxelChunk?[] m_chunks;
        readonly byte[] m_states;
        int m_index;

        internal Enumerator(Point3[] coordinates, VoxelChunk?[] chunks, byte[] states) {
            m_coordinates = coordinates;
            m_chunks = chunks;
            m_states = states;
            m_index = -1;
            Current = default;
        }

        public (Point3 Coordinates, VoxelChunk? Chunk) Current { get; private set; }

        public readonly Enumerator GetEnumerator() => this;

        public bool MoveNext() {
            while (++m_index < m_states.Length) {
                if (m_states[m_index] == Occupied) {
                    Current = (m_coordinates[m_index], m_chunks[m_index]);
                    return true;
                }
            }
            return false;
        }
    }
}
