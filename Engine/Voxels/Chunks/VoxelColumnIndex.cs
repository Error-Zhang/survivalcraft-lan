namespace Engine.Voxels.Chunks {
    // 写入方串行操作，读取不加锁。读取可能得到变更前的结果。
    public sealed class VoxelColumnIndex<TColumn> where TColumn : class {
        const int InitialCapacity = 256;

        // 坐标和列一同发布，避免读到槽位复用前后的混合值。
        sealed class Entry(Point2 coordinates, TColumn column) {
            public readonly Point2 Coordinates = coordinates;
            public readonly TColumn Column = column;
        }

        sealed class Table(int capacity) {
            public readonly Entry[] Entries = new Entry[capacity];
            public readonly byte[] Tombstones = new byte[capacity];
            public int UsedSlots;
        }

        volatile Table m_table = new(InitialCapacity);
        int m_count;

        public TColumn Find(Point2 coordinates) {
            Table table = m_table;
            Entry[] entries = table.Entries;
            int mask = entries.Length - 1;
            int start = GetStartIndex(coordinates, mask);
            int index = start;
            do {
                Entry entry = Volatile.Read(ref entries[index]);
                if (entry != null) {
                    if (entry.Coordinates == coordinates) {
                        return entry.Column;
                    }
                }
                else if (Volatile.Read(ref table.Tombstones[index]) == 0) {
                    return null;
                }
                index = (index + 1) & mask;
            }
            while (index != start);
            return null;
        }

        public bool TryAdd(Point2 coordinates, TColumn column) {
            ArgumentNullException.ThrowIfNull(column);
            if (Find(coordinates) != null) {
                return false;
            }

            Table table = m_table;
            int capacity = table.Entries.Length;
            if (table.UsedSlots >= capacity - capacity / 4) {
                // 已用槽位过多时清理墓碑。活跃列过半时扩容。
                int newCapacity = m_count >= capacity / 2 ? checked(capacity * 2) : capacity;
                Table replacement = new(newCapacity);
                foreach (Entry existing in table.Entries) {
                    if (existing != null) {
                        Insert(replacement, existing);
                    }
                }
                m_table = replacement;
                table = replacement;
            }

            Insert(table, new Entry(coordinates, column));
            m_count++;
            return true;
        }

        public bool TryRemove(Point2 coordinates, TColumn column) {
            ArgumentNullException.ThrowIfNull(column);
            Table table = m_table;
            Entry[] entries = table.Entries;
            int mask = entries.Length - 1;
            int start = GetStartIndex(coordinates, mask);
            int index = start;
            do {
                Entry current = entries[index];
                if (current?.Coordinates == coordinates) {
                    if (!ReferenceEquals(current.Column, column)) {
                        return false;
                    }
                    // 先公开墓碑。读到空引用的线程仍会探查后续槽位。
                    Volatile.Write(ref table.Tombstones[index], 1);
                    Volatile.Write(ref entries[index], null);
                    m_count--;
                    return true;
                }
                if (current == null && table.Tombstones[index] == 0) {
                    return false;
                }
                index = (index + 1) & mask;
            }
            while (index != start);
            return false;
        }

        static void Insert(Table table, Entry entry) {
            Entry[] entries = table.Entries;
            int mask = entries.Length - 1;
            int index = GetStartIndex(entry.Coordinates, mask);
            while (entries[index] != null) {
                index = (index + 1) & mask;
            }
            if (table.Tombstones[index] == 0) {
                table.UsedSlots++;
            }
            // 复用槽位时保留墓碑，已读到空引用的线程仍能继续探查。
            Volatile.Write(ref entries[index], entry);
        }

        static int GetStartIndex(Point2 coordinates, int mask) {
            uint hash = unchecked((uint)coordinates.X * 0x9E3779B1u + (uint)coordinates.Y * 0x85EBCA77u);
            return (int)((hash ^ (hash >> 16)) & (uint)mask);
        }
    }
}
