using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class FoundationCollectionsTest {
    [Fact]
    public void InvalidSingleElementOperationsLeaveCountAndCapacityIntact() {
        DynamicArray<int> items = new(2) { 4, 5 };
        Assert.Throws<IndexOutOfRangeException>(() => items.RemoveAt(-1));
        Assert.Throws<IndexOutOfRangeException>(() => items.Insert(-1, 6));
        Assert.Equal(2, items.Capacity);
        Assert.Equal(new[] { 4, 5 }, items);
    }

    [Fact]
    public void AppendSupportsListsAndSelfWithOrWithoutARentedBufferGrowth() {
        DynamicArray<int> items = new(16);
        List<int> source = [4, 5, 6];
        items.AddRange(source);
        items.AddRange(items);
        Assert.Equal(new[] { 4, 5, 6, 4, 5, 6 }, items);

        DynamicArray<int> pooled = new ReusingAllocator();
        pooled.AddRange(new[] { 1, 2, 3, 4 });
        pooled.AddRange(pooled.Array);
        Assert.Equal(new[] { 1, 2, 3, 4, 1, 2, 3, 4 }, pooled);
        pooled.RemoveRange(pooled);
        Assert.Empty(pooled);
    }

    [Fact]
    public void ShrinkingReleasesReferencesAndCountGrowthReusesCapacity() {
        DynamicArray<string> items = new(8) { "first", "second" };
        items.Count = 1;
        Assert.Null(items.Array[1]);
        items.Array[1] = "reserved";
        items.Count = 2;
        Assert.Equal("reserved", items[1]);

        ReusingAllocator numeric = new();
        for (int i = 1; i <= 1_000; i++) {
            numeric.Count = i;
            numeric.Array[i - 1] = i;
        }
        Assert.Equal(1_000, numeric[999]);
        Assert.InRange(numeric.Allocations, 1, 10);
    }

    [Fact]
    public void DynamicEnumeratorRejectsInvalidCurrentAndStructuralChanges() {
        DynamicArray<int> items = [1, 2];
        var enumerator = items.GetEnumerator();
        Assert.Throws<InvalidOperationException>(() => enumerator.Current);
        Assert.True(enumerator.MoveNext());
        items[0] = 9;
        Assert.Equal(9, enumerator.Current);
        items.Add(3);
        Assert.Throws<InvalidOperationException>(() => enumerator.MoveNext());
    }

    [Fact]
    public void DefaultReadOnlyViewActsAsEmptyAndListViewRemainsLive() {
        ReadOnlyList<int> empty = default;
        Assert.Empty(empty);
        Assert.Equal(-1, empty.IndexOf(1));
        Assert.Throws<ArgumentNullException>(() => empty.Find(null));
        var enumerator = empty.GetEnumerator();
        Assert.False(enumerator.MoveNext());
        Assert.False(enumerator.MoveNext());
        Assert.Throws<InvalidOperationException>(() => enumerator.Current);

        List<int> list = [1];
        ReadOnlyList<int> view = list.ToReadOnlyList();
        list.Add(2);
        Assert.Equal(new[] { 1, 2 }, view);
    }

    [Fact]
    public void ByteConversionUsesManagedLayoutAndRejectsShortBuffers() {
        Assert.Equal(1, Utilities.SizeOf<bool>());
        Assert.Equal(2, Utilities.SizeOf<char>());
        byte[] encoded = Utilities.StructureToArray('字');
        Assert.Equal(2, encoded.Length);
        Assert.Equal('字', Utilities.ArrayToStructure<char>(encoded));
        Assert.Throws<ArgumentOutOfRangeException>(() => Utilities.ArrayToStructure<int>(new byte[3]));
    }

    sealed class ReusingAllocator : DynamicArray<int> {
        public int Allocations { get; private set; }

        protected override int[] Allocate(int capacity) {
            Allocations++;
            return new int[capacity];
        }

        protected override void Free(int[] array) => System.Array.Clear(array);
    }
}
