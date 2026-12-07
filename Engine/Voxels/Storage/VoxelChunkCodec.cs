namespace Engine.Voxels {
    // 编码顺序与区块内存一致。同质区块只保存一个值，全空气区块只保存标记。
    public static class VoxelChunkCodec {
        const byte Empty = 0;
        const byte Uniform = 1;
        const byte Runs = 2;

        public const int MaximumEncodedSize = 1 + VoxelChunk.CellCount * VoxelRunCodec.RecordSize;
        public const int MaximumEncodedSizeWithLight = 1 + VoxelChunk.CellCount * (VoxelRunCodec.RecordSize + 1);

        public static int Write(Span<byte> destination, VoxelChunk chunk) => Write(destination, chunk, includeLight: false);

        public static int Write(Span<byte> destination, VoxelChunk chunk, bool includeLight) {
            if (chunk == null) {
                return WriteUniform(destination, 0, includeLight);
            }
            ulong cellMask = includeLight ? VoxelValue.PackedMask : ~VoxelValue.PackedLightMask;
            ReadOnlySpan<VoxelValue> cells = chunk.GetDenseCells(out VoxelValue uniform);
            if (cells.IsEmpty) {
                return WriteUniform(destination, uniform.Packed & cellMask, includeLight);
            }

            // 光照由载入阶段重算。仅光照不同的稠密区块仍可用同质编码。
            ulong first = VoxelChunk.ReadPackedCell(in cells[0]) & cellMask;
            int firstLength = 1;
            ulong nextRun = first;
            for (; firstLength < cells.Length; firstLength++) {
                nextRun = VoxelChunk.ReadPackedCell(in cells[firstLength]) & cellMask;
                if (nextRun != first) {
                    break;
                }
            }
            if (firstLength == cells.Length) {
                return WriteUniform(destination, first, includeLight);
            }

            int offset = 1;
            int nextIndex = firstLength;
            while (firstLength > VoxelRunCodec.MaximumRunLength) {
                offset += VoxelRunCodec.WritePacked(destination[offset..], first, VoxelRunCodec.MaximumRunLength, includeLight);
                firstLength -= VoxelRunCodec.MaximumRunLength;
            }
            offset += VoxelRunCodec.WritePacked(destination[offset..], first, firstLength, includeLight);
            destination[0] = Runs;
            ulong run = nextRun;
            int length = 1;
            foreach (ref readonly VoxelValue cell in cells[(nextIndex + 1)..]) {
                ulong next = VoxelChunk.ReadPackedCell(in cell) & cellMask;
                if (next == run && length < VoxelRunCodec.MaximumRunLength) {
                    length++;
                }
                else {
                    offset += VoxelRunCodec.WritePacked(destination[offset..], run, length, includeLight);
                    run = next;
                    length = 1;
                }
            }
            return offset + VoxelRunCodec.WritePacked(destination[offset..], run, length, includeLight);
        }

        // 无数据的区块使用空引用，调用方可按需分配空气区块。
        public static int Read(ReadOnlySpan<byte> source, Point3 coordinates, out VoxelChunk chunk) =>
            Read(source, coordinates, out chunk, includeLight: false);

        public static int Read(ReadOnlySpan<byte> source, Point3 coordinates, out VoxelChunk chunk, bool includeLight) {
            if (source.IsEmpty) {
                throw new InvalidDataException("Truncated voxel chunk.");
            }
            if (source[0] == Empty) {
                chunk = null;
                return 1;
            }
            if (source[0] == Uniform) {
                int size = VoxelRunCodec.Read(source[1..], out VoxelValue value, out int length, includeLight);
                if (length != 1) {
                    throw new InvalidDataException("Invalid uniform voxel chunk.");
                }
                chunk = new VoxelChunk(coordinates, value);
                return 1 + size;
            }
            if (source[0] != Runs) {
                throw new InvalidDataException("Unknown voxel chunk encoding.");
            }

            int offset = 1 + VoxelRunCodec.Read(source[1..], out VoxelValue first, out int filled, includeLight);
            while (filled < VoxelChunk.CellCount) {
                offset += VoxelRunCodec.Read(source[offset..], out VoxelValue value, out int length, includeLight);
                int runEnd = filled + length;
                ValidateRunEnd(runEnd);
                if (value != first) {
                    VoxelValue[] cells = GC.AllocateUninitializedArray<VoxelValue>(VoxelChunk.CellCount);
                    cells.AsSpan(0, filled).Fill(first);
                    cells.AsSpan(filled, length).Fill(value);
                    offset = ReadRemainingRuns(source, cells, runEnd, offset, includeLight);
                    chunk = VoxelChunk.FromDenseStorage(coordinates, cells);
                    return offset;
                }
                filled = runEnd;
            }
            chunk = first != default ? new VoxelChunk(coordinates, first) : null;
            return offset;
        }

        static int ReadRemainingRuns(ReadOnlySpan<byte> source, Span<VoxelValue> cells, int filled, int offset, bool includeLight) {
            while (filled < cells.Length) {
                offset += VoxelRunCodec.Read(source[offset..], out VoxelValue value, out int length, includeLight);
                int runEnd = filled + length;
                ValidateRunEnd(runEnd);
                cells.Slice(filled, length).Fill(value);
                filled = runEnd;
            }
            return offset;
        }

        internal static VoxelValue ReadCell(ReadOnlySpan<byte> source, int cellIndex, bool includeLight) {
            VoxelChunk.CheckIndex(cellIndex);
            if (source[0] == Uniform) {
                VoxelRunCodec.Read(source[1..], out VoxelValue uniform, out _, includeLight);
                return uniform;
            }

            return ReadCellFromRuns(source[1..], cellIndex, includeLight);
        }

        internal static VoxelValue ReadCellFromRuns(ReadOnlySpan<byte> runs, int cellIndex, bool includeLight) {
            while (!runs.IsEmpty) {
                int size = VoxelRunCodec.Read(runs, out VoxelValue value, out int count, includeLight);
                if (cellIndex < count) {
                    return value;
                }
                cellIndex -= count;
                runs = runs[size..];
            }
            throw new InvalidDataException("区块记录未覆盖指定格子。");
        }

        internal static int FindTopmostBlock(ReadOnlySpan<byte> source, int columnStart, bool includeLight) {
            if (source[0] == Uniform) {
                VoxelRunCodec.Read(source[1..], out VoxelValue uniform, out _, includeLight);
                return uniform.BlockId == 0 ? -1 : VoxelChunk.Size - 1;
            }

            return FindTopmostBlockFromRuns(source[1..], columnStart, includeLight);
        }

        internal static int FindTopmostBlockFromRuns(ReadOnlySpan<byte> runs, int columnStart, bool includeLight) {
            int highest = -1;
            int columnEnd = columnStart + VoxelChunk.Size;
            int runStart = 0;
            while (runStart < columnEnd) {
                int size = VoxelRunCodec.Read(runs, out VoxelValue value, out int count, includeLight);
                int runEnd = runStart + count;
                if (runEnd > columnStart && value.BlockId != 0) {
                    highest = Math.Min(runEnd, columnEnd) - columnStart - 1;
                }
                runStart = runEnd;
                runs = runs[size..];
            }
            return highest;
        }

        static void ValidateRunEnd(int end) {
            if (end > VoxelChunk.CellCount) {
                throw new InvalidDataException("Invalid voxel chunk run length.");
            }
        }

        static int WriteUniform(Span<byte> destination, ulong packed, bool includeLight) {
            if (packed == 0) {
                destination[0] = Empty;
                return 1;
            }
            int size = VoxelRunCodec.WritePacked(destination[1..], packed, 1, includeLight);
            destination[0] = Uniform;
            return 1 + size;
        }
    }
}
