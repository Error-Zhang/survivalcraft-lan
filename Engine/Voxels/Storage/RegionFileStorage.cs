#nullable enable

using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;

namespace Engine.Voxels;

// 所有名称都相对于当前世界的区域目录。
public interface IRegionFileSystem {
    Stream? OpenExisting(string name);
    Stream Create(string name);
    IEnumerable<string> ListFiles();
    bool Exists(string name);
    void Delete(string name);
    void Move(string sourceName, string destinationName);
}

// 同一区域目录由一个存储实例独占管理。
public sealed class RegionFileStorage : IDisposable {
    const int RegionChunkBits = 4;
    const int RegionChunkCount = 1 << RegionChunkBits;
    const int RegionChunkMask = RegionChunkCount - 1;
    const int EntryCount = RegionChunkCount * RegionChunkCount;
    const int EntryBytes = 2 * sizeof(int);
    const int DirectoryBytes = EntryCount * EntryBytes;
    const int HeaderBytes = sizeof(uint) + DirectoryBytes;
    const int MaxDataBytes = 1 << 20;
    const int MaxRegionBytes = 1 << 28;
    const int ExtraSpaceBytes = 1024;
    const string TemporaryName = "tmp";
    const string PendingExtension = ".new";

    readonly record struct Entry(int Offset, int Size);
    readonly record struct RegionKey(int X, int? Layer, int Z);
    readonly record struct OpenRegion(RegionKey Key, Stream Stream);

    readonly Lock m_lock = new();
    readonly Dictionary<RegionKey, LinkedListNode<OpenRegion>> m_opened = [];
    readonly LinkedList<OpenRegion> m_recent = new();
    readonly IRegionFileSystem m_files;
    readonly int m_maxOpen;
    bool m_disposed;

    public RegionFileStorage(IRegionFileSystem files, int maxOpenFiles = 100) {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxOpenFiles);
        m_files = files;
        m_maxOpen = maxOpenFiles;
        RecoverPendingFiles();
    }

    public int Load(Point2 chunk, Span<byte> buffer) =>
        Load(GetRegion(chunk.X, chunk.Y), GetChunkIndex(chunk.X, chunk.Y), buffer);

    public int Load(Point3 section, Span<byte> buffer) =>
        Load(GetRegion(section.X, section.Z, section.Y), GetChunkIndex(section.X, section.Z), buffer);

    internal bool HasRecord(Point3 section) {
        lock (m_lock) {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            Stream? stream = Open(GetRegion(section.X, section.Z, section.Y), create: false);
            return stream != null && ReadEntry(stream, GetChunkIndex(section.X, section.Z)).Offset != 0;
        }
    }

    int Load(RegionKey region, int index, Span<byte> buffer) {
        lock (m_lock) {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            Stream? stream = Open(region, create: false);
            if (stream == null) {
                return -1;
            }
            Entry entry = ReadEntry(stream, index);
            if (entry.Offset == 0) {
                return -1;
            }
            ReadData(stream, entry, buffer);
            return entry.Size;
        }
    }

    public void Save(Point2 chunk, ReadOnlySpan<byte> data) =>
        Save(GetRegion(chunk.X, chunk.Y), GetChunkIndex(chunk.X, chunk.Y), data);

    public void Save(Point3 section, ReadOnlySpan<byte> data) =>
        Save(GetRegion(section.X, section.Z, section.Y), GetChunkIndex(section.X, section.Z), data);

    void Save(RegionKey region, int index, ReadOnlySpan<byte> data) {
        if (data.Length is <= 0 or > MaxDataBytes) {
            throw new ArgumentOutOfRangeException(nameof(data));
        }
        lock (m_lock) {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            Stream stream = Open(region, create: true)!;
            Span<Entry> entries = stackalloc Entry[EntryCount];
            ReadEntries(stream, entries);
            int offset = entries[index].Offset;
            long length = stream.Length;
            if (offset == 0) {
                offset = GetBoundedLength(length);
                Resize(stream, length + GetReservedBytes(data.Length));
            }
            else {
                int nextOffset = FindNextOffset(entries, offset);
                if (nextOffset > 0) {
                    if ((long)offset + sizeof(uint) + data.Length > nextOffset) {
                        Repack(region, stream, entries, index, data);
                        return;
                    }
                }
                else if ((long)offset + sizeof(uint) + data.Length > length) {
                    Resize(stream, (long)offset + GetReservedBytes(data.Length));
                }
            }
            WriteData(stream, offset, data);
            WriteEntry(stream, index, new(offset, data.Length));
            stream.Flush();
        }
    }

    Stream? Open(RegionKey region, bool create) {
        if (m_opened.TryGetValue(region, out LinkedListNode<OpenRegion>? node)) {
            if (node != m_recent.First) {
                m_recent.Remove(node);
                m_recent.AddFirst(node);
            }
            return node.Value.Stream;
        }
        string name = GetRegionName(region);
        Stream? stream = m_files.OpenExisting(name);
        if (stream == null) {
            if (!create) {
                return null;
            }
            stream = m_files.Create(name);
            try {
                Span<Entry> emptyDirectory = stackalloc Entry[EntryCount];
                emptyDirectory.Clear();
                WriteHeader(stream, emptyDirectory);
                stream.Flush();
            }
            catch (Exception initializationError) {
                try {
                    try {
                        stream.Dispose();
                    }
                    finally {
                        // 首次写入失败，移除本次创建的文件，让下一次写入重新创建文件头。
                        m_files.Delete(name);
                    }
                }
                catch (Exception cleanupError) {
                    throw new AggregateException($"Failed to initialize and remove region file {name}.", initializationError, cleanupError);
                }
                throw;
            }
        }
        else {
            try {
                Span<byte> magic = stackalloc byte[sizeof(uint)];
                if (stream.Length is < HeaderBytes or > MaxRegionBytes) {
                    throw new InvalidDataException($"Invalid region file length for {name}.");
                }
                stream.Position = 0;
                stream.ReadExactly(magic);
                if (!magic.SequenceEqual("RGN2"u8)) {
                    throw new InvalidDataException($"Invalid region file magic for {name}.");
                }
            }
            catch {
                stream.Dispose();
                throw;
            }
        }
        try {
            if (m_opened.Count == m_maxOpen) {
                Close(m_recent.Last!.Value.Key);
            }
            m_opened.Add(region, m_recent.AddFirst(new OpenRegion(region, stream)));
            return stream;
        }
        catch {
            stream.Dispose();
            throw;
        }
    }

    void Repack(RegionKey region, Stream source, ReadOnlySpan<Entry> oldEntries, int changed, ReadOnlySpan<byte> data) {
        Span<Entry> newEntries = stackalloc Entry[EntryCount];
        newEntries.Clear();
        int nextOffset = HeaderBytes;
        int largest = 0;
        for (int index = 0; index < oldEntries.Length; index++) {
            int size = index == changed ? data.Length : oldEntries[index].Size;
            if (size == 0) {
                continue;
            }
            newEntries[index] = new Entry(nextOffset, size);
            nextOffset = GetBoundedLength((long)nextOffset + GetReservedBytes(size));
            if (index != changed) {
                largest = Math.Max(largest, size);
            }
        }
        using (Stream destination = m_files.Create(TemporaryName)) {
            Resize(destination, nextOffset);
            WriteHeader(destination, newEntries);
            byte[] scratch = ArrayPool<byte>.Shared.Rent(largest);
            try {
                for (int index = 0; index < newEntries.Length; index++) {
                    Entry entry = newEntries[index];
                    if (index == changed) {
                        WriteData(destination, entry.Offset, data);
                    }
                    else if (entry.Offset != 0) {
                        Span<byte> payload = scratch.AsSpan(0, entry.Size);
                        ReadData(source, oldEntries[index], payload);
                        WriteData(destination, entry.Offset, payload);
                    }
                }
            }
            finally {
                ArrayPool<byte>.Shared.Return(scratch);
            }
            destination.Flush();
        }

        // 完整写入临时文件后才释放原文件句柄并替换。中断后可在下次打开时恢复。
        Close(region);
        string name = GetRegionName(region);
        string pendingName = name + PendingExtension;
        m_files.Move(TemporaryName, pendingName);
        m_files.Move(pendingName, name);
    }

    void RecoverPendingFiles() {
        m_files.Delete(TemporaryName);
        foreach (string name in m_files.ListFiles()) {
            if (!name.StartsWith("Region ", StringComparison.Ordinal)
                || !name.EndsWith(".dat" + PendingExtension, StringComparison.Ordinal)) {
                continue;
            }
            string originalName = name[..^PendingExtension.Length];
            if (m_files.Exists(originalName)) {
                m_files.Delete(name);
            }
            else {
                m_files.Move(name, originalName);
            }
        }
    }

    void Close(RegionKey region) {
        if (m_opened.Remove(region, out LinkedListNode<OpenRegion>? node)) {
            m_recent.Remove(node);
            node.Value.Stream.Dispose();
        }
    }

    public void Dispose() {
        lock (m_lock) {
            if (m_disposed) {
                return;
            }
            m_disposed = true;
            while (m_recent.First is { } node) {
                Close(node.Value.Key);
            }
        }
    }

    static RegionKey GetRegion(int x, int z, int? layer = null) => new(x >> RegionChunkBits, layer, z >> RegionChunkBits);

    static int GetChunkIndex(int x, int z) => (x & RegionChunkMask) + RegionChunkCount * (z & RegionChunkMask);

    static string GetRegionName(RegionKey region) => region.Layer is int layer
        ? string.Create(CultureInfo.InvariantCulture, $"Region {region.X},{layer},{region.Z}.dat")
        : string.Create(CultureInfo.InvariantCulture, $"Region {region.X},{region.Z}.dat");

    static int GetEntryPosition(int index) => sizeof(uint) + index * EntryBytes;

    static int GetReservedBytes(int dataBytes) => sizeof(uint) + dataBytes + ExtraSpaceBytes;

    static int FindNextOffset(ReadOnlySpan<Entry> entries, int offset) {
        int nextOffset = 0;
        foreach (Entry other in entries) {
            if (other.Offset > offset && (nextOffset == 0 || other.Offset < nextOffset)) {
                nextOffset = other.Offset;
            }
        }
        return nextOffset;
    }

    static void Resize(Stream stream, long length) => stream.SetLength(GetBoundedLength(length));

    static int GetBoundedLength(long length) => length <= MaxRegionBytes
        ? (int)length
        : throw new InvalidOperationException("Region file too large.");

    static Entry ReadEntry(Stream stream, int index) {
        Span<byte> bytes = stackalloc byte[EntryBytes];
        stream.Position = GetEntryPosition(index);
        stream.ReadExactly(bytes);
        return ReadEntry(bytes, stream.Length);
    }

    static Entry ReadEntry(ReadOnlySpan<byte> bytes, long fileLength) {
        int offset = BinaryPrimitives.ReadInt32LittleEndian(bytes);
        int size = BinaryPrimitives.ReadInt32LittleEndian(bytes[sizeof(int)..]);
        if (offset == 0 && size == 0) {
            return default;
        }
        if (offset < HeaderBytes || size is <= 0 or > MaxDataBytes || (long)offset + sizeof(uint) + size > fileLength) {
            throw new InvalidDataException("Region file entry range is out of bounds.");
        }
        return new Entry(offset, size);
    }

    static void ReadEntries(Stream stream, Span<Entry> entries) {
        Span<byte> bytes = stackalloc byte[DirectoryBytes];
        stream.Position = sizeof(uint);
        stream.ReadExactly(bytes);
        long fileLength = stream.Length;
        for (int index = 0; index < entries.Length; index++) {
            entries[index] = ReadEntry(bytes[(index * EntryBytes)..], fileLength);
        }
    }

    static void ReadData(Stream stream, Entry entry, Span<byte> buffer) {
        if (entry.Size > buffer.Length) {
            throw new InvalidDataException("Region file chunk exceeds the storage buffer.");
        }
        stream.Position = entry.Offset;
        Span<byte> magic = stackalloc byte[sizeof(uint)];
        stream.ReadExactly(magic);
        if (!magic.SequenceEqual("CHK3"u8)) {
            throw new InvalidDataException("Invalid region file chunk magic.");
        }
        stream.ReadExactly(buffer[..entry.Size]);
    }

    static void WriteData(Stream stream, int offset, ReadOnlySpan<byte> data) {
        stream.Position = offset;
        stream.Write("CHK3"u8);
        stream.Write(data);
    }

    static void WriteHeader(Stream stream, ReadOnlySpan<Entry> entries) {
        Span<byte> bytes = stackalloc byte[HeaderBytes];
        "RGN2"u8.CopyTo(bytes);
        for (int index = 0; index < entries.Length; index++) {
            EncodeEntry(bytes[GetEntryPosition(index)..], entries[index]);
        }
        stream.Position = 0;
        stream.Write(bytes);
    }

    static void WriteEntry(Stream stream, int index, Entry entry) {
        Span<byte> bytes = stackalloc byte[EntryBytes];
        EncodeEntry(bytes, entry);
        stream.Position = GetEntryPosition(index);
        stream.Write(bytes);
    }

    static void EncodeEntry(Span<byte> bytes, Entry entry) {
        BinaryPrimitives.WriteInt32LittleEndian(bytes, entry.Offset);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[sizeof(int)..], entry.Size);
    }
}
