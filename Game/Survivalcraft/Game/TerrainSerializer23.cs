using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using Engine;

namespace Game {
    public class TerrainSerializer23 : IDisposable {
        public interface IStorage : IDisposable {
            void Open(string directoryName, string suffix);

            int Load(Point2 coords, byte[] buffer);

            void Save(Point2 coords, byte[] buffer, int size);
        }

        public class RegionFileStorage : IStorage {
            public struct DirectoryEntry {
                public int Offset;

                public int Size;
            }

            const int MaxOpenedStreams = 100;

            const int ExtraSpaceBytes = 1024;

            // ReSharper disable UnusedMember.Local
            const int RegionChunksBits = 4;

            const int RegionChunksCount = 16;

            const int RegionDirectoryOffset = 4;

            const int RegionDirectoryEntrySize = 8;

            const int RegionChunksCountMinusOne = 15;

            const int RegionDataOffset = 2052;

            const int RegionChunkDataOffset = 4;
            // ReSharper restore UnusedMember.Local

            static uint RegionMagic = MakeFourCC("RGN1");

            static uint RegionChunkMagic = MakeFourCC("CHK1");

            public string RegionsDirectoryName;

            string TmpFilePath;

            Dictionary<Point2, Stream> StreamsByRegion = [];

            Queue<Stream> OpenedStreams = new();

            public virtual void Dispose() {
                while (OpenedStreams.Count > 0) {
                    OpenedStreams.Dequeue().Dispose();
                }
            }

            public virtual void Open(string directoryName, string suffix) {
                RegionsDirectoryName = Storage.CombinePaths(directoryName, $"Regions{suffix}");
                Storage.CreateDirectory(RegionsDirectoryName);
                TmpFilePath = Storage.CombinePaths(RegionsDirectoryName, "tmp");
                Storage.DeleteFile(TmpFilePath);
                foreach (string item in Storage.ListFileNames(RegionsDirectoryName)) {
                    if (Storage.GetExtension(item) == ".new") {
                        string text = Storage.CombinePaths(RegionsDirectoryName, item);
                        string text2 = Storage.ChangeExtension(text, "");
                        if (!Storage.FileExists(text2)) {
                            Storage.MoveFile(text, text2);
                        }
                        else {
                            Storage.DeleteFile(text);
                        }
                    }
                }
            }

            public virtual int Load(Point2 coords, byte[] buffer) {
                Point2 region = new(coords.X >> 4, coords.Y >> 4);
                Point2 chunk = new(coords.X & 0xF, coords.Y & 0xF);
                Stream regionStream = GetRegionStream(region, false);
                if (regionStream != null) {
                    using (BinaryReader reader = new(regionStream, Encoding.UTF8, true)) {
                        DirectoryEntry directoryEntry = ReadDirectoryEntry(reader, chunk);
                        if (directoryEntry.Offset > 0) {
                            ReadData(reader, directoryEntry.Offset, buffer, directoryEntry.Size);
                            return directoryEntry.Size;
                        }
                    }
                }
                return -1;
            }

            public virtual void Save(Point2 coords, byte[] buffer, int size) {
                Point2 region = new(coords.X >> 4, coords.Y >> 4);
                Point2 point = new(coords.X & 0xF, coords.Y & 0xF);
                Stream regionStream = GetRegionStream(region, true);
                string text = null;
                using (BinaryReader reader = new(regionStream, Encoding.UTF8, true)) {
                    using (BinaryWriter writer = new(regionStream, Encoding.UTF8, true)) {
                        int num = point.X + ChunkSizeX * point.Y;
                        DirectoryEntry[] array = ReadDirectoryEntries(reader);
                        DirectoryEntry directoryEntry = array[num];
                        DirectoryEntry entry;
                        if (directoryEntry.Offset > 0) {
                            int num2 = FindNextEntryIndex(array, num);
                            if (num2 >= 0) {
                                int num3 = array[num2].Offset - directoryEntry.Offset - 4;
                                if (size <= num3) {
                                    WriteData(writer, directoryEntry.Offset, buffer, size);
                                    Point2 chunk = point;
                                    entry = new DirectoryEntry { Offset = directoryEntry.Offset, Size = size };
                                    WriteDirectoryEntry(writer, chunk, entry);
                                    regionStream.Flush();
                                }
                                else {
                                    text = GetRegionPath(region);
                                    using (Stream stream = Storage.OpenFile(TmpFilePath, OpenFileMode.Create)) {
                                        using (BinaryWriter binaryWriter = new(stream)) {
                                            DirectoryEntry[] array2 = new DirectoryEntry[array.Length];
                                            int num4 = RegionDataOffset;
                                            for (int i = 0; i < array.Length; i++) {
                                                if (i == num) {
                                                    array2[i].Offset = num4;
                                                    array2[i].Size = size;
                                                    num4 += CalculateIdealEntrySpace(array2[i].Size);
                                                }
                                                else if (array[i].Offset > 0) {
                                                    array2[i].Offset = num4;
                                                    array2[i].Size = array[i].Size;
                                                    num4 += CalculateIdealEntrySpace(array2[i].Size);
                                                }
                                            }
                                            ResizeStream(stream, num4);
                                            binaryWriter.Write(RegionMagic);
                                            WriteDirectoryEntries(binaryWriter, array2);
                                            byte[] buffer2 = new byte[array.Max(e => e.Size)];
                                            for (int j = 0; j < array.Length; j++) {
                                                if (j == num) {
                                                    WriteData(binaryWriter, array2[j].Offset, buffer, size);
                                                }
                                                else if (array[j].Offset > 0) {
                                                    ReadData(reader, array[j].Offset, buffer2, array[j].Size);
                                                    WriteData(binaryWriter, array2[j].Offset, buffer2, array2[j].Size);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                            else {
                                if (directoryEntry.Offset + 4 + size > regionStream.Length) {
                                    ResizeStream(regionStream, directoryEntry.Offset + CalculateIdealEntrySpace(size));
                                }
                                WriteData(writer, directoryEntry.Offset, buffer, size);
                                Point2 chunk2 = point;
                                entry = new DirectoryEntry { Offset = directoryEntry.Offset, Size = size };
                                WriteDirectoryEntry(writer, chunk2, entry);
                                regionStream.Flush();
                            }
                        }
                        else {
                            int num5 = (int)regionStream.Length;
                            ResizeStream(regionStream, num5 + CalculateIdealEntrySpace(size));
                            WriteData(writer, num5, buffer, size);
                            Point2 chunk3 = point;
                            entry = new DirectoryEntry { Offset = num5, Size = size };
                            WriteDirectoryEntry(writer, chunk3, entry);
                            regionStream.Flush();
                        }
                    }
                }
                if (text != null) {
                    regionStream.Dispose();
                    string text2 = $"{text}.new";
                    Storage.MoveFile(TmpFilePath, text2);
                    Storage.MoveFile(text2, text);
                }
            }

            public virtual string GetRegionPath(Point2 region) => $"{RegionsDirectoryName}/Region {region.X},{region.Y}.dat";

            public virtual Stream GetRegionStream(Point2 region, bool createNew) {
                if (!StreamsByRegion.TryGetValue(region, out Stream value)
                    || value == null
                    || !value.CanRead) {
                    string regionPath = GetRegionPath(region);
                    if (Storage.FileExists(regionPath)) {
                        value = Storage.OpenFile(regionPath, OpenFileMode.ReadWrite);
                        using (BinaryReader binaryReader = new(value, Encoding.UTF8, true)) {
                            if (binaryReader.ReadUInt32() != RegionMagic) {
                                throw new InvalidOperationException($"Invalid region file {region} magic.");
                            }
                        }
                        OpenedStreams.Enqueue(value);
                    }
                    else if (createNew) {
                        value = Storage.OpenFile(regionPath, OpenFileMode.Create);
                        OpenedStreams.Enqueue(value);
                        using (BinaryWriter binaryWriter = new(value, Encoding.UTF8, true)) {
                            binaryWriter.Write(RegionMagic);
                            WriteDirectoryEntries(binaryWriter, new DirectoryEntry[256]);
                        }
                    }
                    else {
                        value = null;
                    }
                    StreamsByRegion[region] = value;
                    while (OpenedStreams.Count > MaxOpenedStreams) {
                        OpenedStreams.Dequeue().Dispose();
                    }
                }
                return value;
            }

            public static void ReadData(BinaryReader reader, int offset, byte[] buffer, int size) {
                reader.BaseStream.Position = offset;
                if (reader.ReadUInt32() != RegionChunkMagic) {
                    throw new InvalidOperationException("Invalid region file chunk magic.");
                }
                if (reader.BaseStream.Read(buffer, 0, size) != size) {
                    throw new InvalidOperationException("Region file is truncated.");
                }
            }

            public static DirectoryEntry ReadDirectoryEntry(BinaryReader reader) {
                DirectoryEntry result = default;
                result.Offset = reader.ReadInt32();
                result.Size = reader.ReadInt32();
                if (result.Size < 0
                    || result.Size > 1048576) {
                    throw new InvalidOperationException("Region file entry size out of bounds, likely corrupt region file.");
                }
                return result;
            }

            public static DirectoryEntry ReadDirectoryEntry(BinaryReader reader, Point2 chunk) {
                int num = chunk.X + ChunkSizeX * chunk.Y;
                reader.BaseStream.Position = 4 + num * RegionDirectoryEntrySize;
                return ReadDirectoryEntry(reader);
            }

            public static DirectoryEntry[] ReadDirectoryEntries(BinaryReader reader) {
                reader.BaseStream.Position = 4L;
                DirectoryEntry[] array = new DirectoryEntry[256];
                for (int i = 0; i < 256; i++) {
                    array[i] = ReadDirectoryEntry(reader);
                }
                return array;
            }

            public static void WriteData(BinaryWriter writer, int offset, byte[] buffer, int size) {
                writer.BaseStream.Position = offset;
                writer.Write(RegionChunkMagic);
                writer.BaseStream.Write(buffer, 0, size);
            }

            public static void WriteDirectoryEntry(BinaryWriter writer, DirectoryEntry entry) {
                writer.Write(entry.Offset);
                writer.Write(entry.Size);
            }

            public static void WriteDirectoryEntry(BinaryWriter writer, Point2 chunk, DirectoryEntry entry) {
                int num = chunk.X + 16 * chunk.Y;
                writer.BaseStream.Position = 4 + num * RegionDirectoryEntrySize;
                WriteDirectoryEntry(writer, entry);
            }

            public static void WriteDirectoryEntries(BinaryWriter writer, DirectoryEntry[] entries) {
                writer.BaseStream.Position = 4L;
                for (int i = 0; i < 256; i++) {
                    WriteDirectoryEntry(writer, entries[i]);
                }
            }

            public static void ResizeStream(Stream stream, int size) {
                if (size > 268435456) {
                    throw new InvalidOperationException("Region file too large.");
                }
                stream.SetLength(size);
            }

            public static int FindNextEntryIndex(DirectoryEntry[] entries, int index) {
                int result = -1;
                int num = int.MaxValue;
                for (int i = 0; i < entries.Length; i++) {
                    int num2 = entries[i].Offset - entries[index].Offset;
                    if (num2 > 0
                        && num2 < num) {
                        num = num2;
                        result = i;
                    }
                }
                return result;
            }

            public static int CalculateIdealEntrySpace(int size) => size + ExtraSpaceBytes + 4;

            public static uint MakeFourCC(string s) => ((uint)s[3] << 24) | ((uint)s[2] << 16) | ((uint)s[1] << 8) | s[0];
        }

        const int ChunkSizeX = 16;

        const int ChunkSizeY = 256;

        const int ChunkSizeZ = 16;

        const int WorstCaseChunkDataSize = 262400;

        object m_lock = new();

        public IStorage m_storage;

        byte[] m_storageBuffer = new byte[WorstCaseChunkDataSize];

        byte[] m_compressBuffer = new byte[WorstCaseChunkDataSize];

        bool m_ioExceptionDealt;

        public TerrainSerializer23() { }

        public TerrainSerializer23(string directoryName, string suffix = "") {
            m_storage = new RegionFileStorage();
            m_storage.Open(directoryName, suffix);
        }

        public virtual bool LoadChunk(TerrainChunk chunk) => LoadChunkData(chunk);

        public virtual void SaveChunk(TerrainChunk chunk) {
            if (chunk.State > TerrainChunkState.InvalidContents4
                && chunk.ModificationCounter > 0) {
                SaveChunkData(chunk);
                chunk.ModificationCounter = 0;
            }
        }

        public virtual bool LoadChunkData(TerrainChunk chunk) {
            lock (m_lock) {
                _ = Time.RealTime;
                try {
                    int num = m_storage.Load(chunk.Coords, m_storageBuffer);
                    if (num < 0) {
                        return false;
                    }
                    DecompressChunkData(chunk, m_storageBuffer, num);
                }
                catch (IOException) {
                    Dispatcher.Dispatch(() => {
                        if (m_ioExceptionDealt) {
                            return;
                        }
                        m_ioExceptionDealt = true;
                        GameManager.DisposeProject();
                        ScreensManager.SwitchScreen("Play");
                        ViewGameLogDialog dialog = new();
                        dialog.SetErrorHead(11, 14);
                        DialogsManager.ShowDialog(null, dialog);
                    }
                    );
                    return false;
                }
                catch (Exception e) {
                    Log.Error(ExceptionManager.MakeFullErrorMessage($"Error loading chunk ({chunk.Coords.X},{chunk.Coords.Y}).", e));
                }
                _ = Time.RealTime;
                return true;
            }
        }

        public virtual void SaveChunkData(TerrainChunk chunk) {
            lock (m_lock) {
                _ = Time.RealTime;
                try {
                    int size = CompressChunkData(chunk, m_storageBuffer);
                    m_storage.Save(chunk.Coords, m_storageBuffer, size);
                }
                catch (Exception e) {
                    Log.Error(ExceptionManager.MakeFullErrorMessage($"Error saving chunk ({chunk.Coords.X},{chunk.Coords.Y}).", e));
                }
                _ = Time.RealTime;
            }
        }

        public virtual void Dispose() {
            Utilities.Dispose(ref m_storage);
        }

        public virtual int CompressChunkData(TerrainChunk chunk, byte[] buffer) {
            int num = 0;
            for (int i = 0; i < ChunkSizeX; i++) {
                for (int j = 0; j < ChunkSizeZ; j++) {
                    int shaftValueFast = chunk.GetShaftValueFast(i, j);
                    m_compressBuffer[num++] = (byte)((Terrain.ExtractTemperature(shaftValueFast) << 4) | Terrain.ExtractHumidity(shaftValueFast));
                }
            }
            int num2 = 0;
            int num3 = -1;
            for (int k = 0; k < ChunkSizeY; k++) {
                for (int l = 0; l < ChunkSizeX; l++) {
                    for (int m = 0; m < ChunkSizeZ; m++) {
                        int num4 = Terrain.ReplaceLight(chunk.GetCellValueFast(m, k, l), 0);
                        if (num2 == 0) {
                            num3 = num4;
                            num2 = 1;
                            continue;
                        }
                        if (num4 != num3) {
                            num = WriteRleValueToBuffer(m_compressBuffer, num, num3, num2);
                            num3 = num4;
                            num2 = 1;
                            continue;
                        }
                        num2++;
                        if (num2 == 271) {
                            num = WriteRleValueToBuffer(m_compressBuffer, num, num3, num2);
                            num2 = 0;
                        }
                    }
                }
            }
            if (num2 > 0) {
                num = WriteRleValueToBuffer(m_compressBuffer, num, num3, num2);
            }
            return Deflate(m_compressBuffer, 0, num, buffer);
        }

        public virtual void DecompressChunkData(TerrainChunk chunk, byte[] buffer, int size) {
            size = UnDeflate(buffer, 0, size, m_compressBuffer);
            int num = 0;
            for (int i = 0; i < ChunkSizeX; i++) {
                for (int j = 0; j < ChunkSizeZ; j++) {
                    byte b = m_compressBuffer[num++];
                    int value = Terrain.ReplaceTemperature(Terrain.ReplaceHumidity(0, b & 0xF), b >> 4);
                    chunk.SetShaftValueFast(i, j, value);
                }
            }
            int num2 = 0;
            int num3 = 0;
            int num4 = 0;
            while (num < size) {
                num = ReadRleValueFromBuffer(m_compressBuffer, num, out int value2, out int count);
                for (int k = 0; k < count; k++) {
                    chunk.SetCellValueFast(num2, num3, num4, value2);
                    num2++;
                    if (num2 >= ChunkSizeX) {
                        num2 = 0;
                        num4++;
                        if (num4 >= ChunkSizeZ) {
                            num4 = 0;
                            num3++;
                        }
                    }
                }
            }
            if (num2 != 0
                || num3 != ChunkSizeY
                || num4 != 0) {
                throw new InvalidOperationException("Corrupt chunk data.");
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ReadIntFromBuffer(byte[] buffer, int i) => buffer[i] + (buffer[i + 1] << 8) + (buffer[i + 2] << 16) + (buffer[i + 3] << 24);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ReadRleValueFromBuffer(byte[] buffer, int i, out int value, out int count) {
            int value2 = ReadIntFromBuffer(buffer, i);
            int num = Terrain.ExtractLight(value2);
            value = Terrain.ReplaceLight(value2, 0);
            if (num < 15) {
                count = num + 1;
                return i + 4;
            }
            count = buffer[i + 4] + 16;
            return i + 5;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void WriteIntToBuffer(byte[] buffer, int i, int data) {
            buffer[i] = (byte)data;
            buffer[i + 1] = (byte)(data >> 8);
            buffer[i + 2] = (byte)(data >> 16);
            buffer[i + 3] = (byte)(data >> 24);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int WriteRleValueToBuffer(byte[] buffer, int i, int value, int count) {
            if (count < 16) {
                int data = Terrain.ReplaceLight(value, count - 1);
                WriteIntToBuffer(buffer, i, data);
                return i + 4;
            }
            if (count <= 271) {
                int data2 = Terrain.ReplaceLight(value, 15);
                WriteIntToBuffer(buffer, i, data2);
                buffer[i + 4] = (byte)(count - 16);
                return i + 5;
            }
            throw new InvalidOperationException("Count too large.");
        }

        public static int Deflate(byte[] input, int offset, int length, byte[] output) {
            MemoryStream memoryStream = new(input, offset, length);
            MemoryStream memoryStream2 = new(output);
            using (DeflateStream destination = new(memoryStream2, CompressionLevel.Fastest, true)) {
                memoryStream.CopyTo(destination);
            }
            return (int)memoryStream2.Position;
        }

        public static int UnDeflate(byte[] input, int offset, int length, byte[] output) {
            MemoryStream stream = new(input, offset, length);
            MemoryStream memoryStream = new(output);
            using (DeflateStream deflateStream = new(stream, CompressionMode.Decompress)) {
                deflateStream.CopyTo(memoryStream);
            }
            return (int)memoryStream.Position;
        }
    }
}