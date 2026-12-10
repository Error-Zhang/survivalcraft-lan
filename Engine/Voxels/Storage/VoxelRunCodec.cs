using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace Engine.Voxels.Storage {
    // 保存方块编号和状态。光照在载入后重算，借用光照位记录游程长度。
    public static class VoxelRunCodec {
        public const int RecordSize = 5;
        const int ExtendedRunLength = VoxelValue.MaximumLight + 1;
        public const int MaximumRunLength = ExtendedRunLength + byte.MaxValue;

        public static int Write(Span<byte> destination, VoxelValue value, int count) {
            ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaximumRunLength);
            return WritePacked(destination, value.Packed & ~VoxelValue.PackedLightMask, count);
        }

        internal static int WritePacked(Span<byte> destination, ulong packed, int count) {
            int size = count < ExtendedRunLength ? RecordSize : RecordSize + 1;
            if (destination.Length < size) {
                throw new ArgumentException("Destination is too short for the voxel run.", nameof(destination));
            }
            ulong lengthBits = (ulong)Math.Min(count - 1, VoxelValue.MaximumLight) << VoxelValue.LightShift;
            ulong record = packed | lengthBits;
            BinaryPrimitives.WriteUInt32LittleEndian(destination, unchecked((uint)record));
            destination[sizeof(uint)] = (byte)(record >> 32);
            if (size > RecordSize) {
                destination[RecordSize] = (byte)(count - ExtendedRunLength);
            }
            return size;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static int WritePacked(Span<byte> destination, ulong packed, int count, bool includeLight) {
            if (!includeLight) {
                return WritePacked(destination, packed, count);
            }
            int size = WritePacked(destination[..^1], packed & ~VoxelValue.PackedLightMask, count);
            destination[size] = (byte)((packed & VoxelValue.PackedLightMask) >> VoxelValue.LightShift);
            return size + 1;
        }

        public static int Read(ReadOnlySpan<byte> source, out VoxelValue value, out int count) {
            if (source.Length < RecordSize) {
                throw new InvalidDataException("Truncated voxel run.");
            }
            ulong record = BinaryPrimitives.ReadUInt32LittleEndian(source) | ((ulong)source[sizeof(uint)] << 32);
            if (record > VoxelValue.PackedMask) {
                throw new InvalidDataException("Invalid voxel run reserved bits.");
            }
            value = VoxelValue.FromPacked(record & ~VoxelValue.PackedLightMask);
            int lengthTag = (int)((record & VoxelValue.PackedLightMask) >> VoxelValue.LightShift);
            if (lengthTag < VoxelValue.MaximumLight) {
                count = lengthTag + 1;
                return RecordSize;
            }
            if (source.Length == RecordSize) {
                throw new InvalidDataException("Truncated voxel run length.");
            }
            count = ExtendedRunLength + source[RecordSize];
            return RecordSize + 1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static int Read(ReadOnlySpan<byte> source, out VoxelValue value, out int count, bool includeLight) {
            int size = Read(source, out value, out count);
            if (!includeLight) {
                return size;
            }
            if (size >= source.Length || source[size] > VoxelValue.MaximumLight) {
                throw new InvalidDataException("Invalid voxel run light value.");
            }
            value = VoxelValue.FromPacked(value.Packed | ((ulong)source[size] << VoxelValue.LightShift));
            return size + 1;
        }
    }
}
