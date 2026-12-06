using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Engine {
    public static class Utilities {
        public static void Swap<T>(ref T a, ref T b) {
            (b, a) = (a, b);
        }

        public static int SizeOf<T>() where T : unmanaged => Unsafe.SizeOf<T>();

        public static unsafe T PtrToStructure<T>(void* ptr) where T : unmanaged => Unsafe.ReadUnaligned<T>(ptr);

        public static T ArrayToStructure<T>(ReadOnlySpan<byte> bytes) where T : unmanaged => MemoryMarshal.Read<T>(bytes);

        public static byte[] StructureToArray<T>(T structure) where T : unmanaged {
            byte[] array = new byte[SizeOf<T>()];
            MemoryMarshal.Write(array, in structure);
            return array;
        }

        public static void Dispose<T>(ref T disposable) where T : IDisposable {
            if (disposable != null) {
                disposable.Dispose();
                disposable = default;
            }
        }

        public static void DisposeCollection<T>(ICollection<T> disposableCollection) where T : IDisposable {
            if (disposableCollection != null) {
                foreach (T item in disposableCollection) {
                    item?.Dispose();
                }
                if (!disposableCollection.IsReadOnly) {
                    disposableCollection.Clear();
                }
            }
        }
    }
}
