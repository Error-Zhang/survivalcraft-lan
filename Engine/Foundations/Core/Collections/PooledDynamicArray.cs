using System.Buffers;
using System.Runtime.CompilerServices;

namespace Engine;

public sealed class PooledDynamicArray<T> : DynamicArray<T>, IDisposable {
    public void Dispose() {
        Count = 0;
        Capacity = 0;
    }

    protected override T[] Allocate(int capacity) {
        T[] rented = ArrayPool<T>.Shared.Rent(capacity);
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) {
            System.Array.Clear(rented);
        }
        return rented;
    }

    protected override void Free(T[] array) =>
        ArrayPool<T>.Shared.Return(array, clearArray: RuntimeHelpers.IsReferenceOrContainsReferences<T>());
}
