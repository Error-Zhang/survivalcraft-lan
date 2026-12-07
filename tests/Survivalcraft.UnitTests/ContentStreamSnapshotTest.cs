using Game;
using Game.IContentReader;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class ContentStreamSnapshotTest {
    [Fact]
    public void RegistryAndReaderOpenIndependentReadOnlyViews() {
        string path = $"Tests/{Guid.NewGuid():N}.bin";
        using ContentInfo content = new(path);
        MemoryStream input = new();
        input.Write([10, 20, 30]);
        content.SetContentStream(input, takeBufferOwnership: true);
        Assert.False(input.CanRead);
        ContentManager.Add(content);
        try {
            using Stream first = ContentManager.GetStream(path);
            using Stream second = (Stream)new ContentStreamReader().Get([content]);
            Assert.False(first.CanWrite);
            Assert.False(Assert.IsType<MemoryStream>(first).TryGetBuffer(out _));
            Assert.Equal(10, first.ReadByte());
            Assert.Equal(20, first.ReadByte());
            Assert.Equal(10, second.ReadByte());
            first.Dispose();
            Assert.Equal(20, second.ReadByte());
            using Stream third = ContentManager.GetStream(path);
            Assert.Equal(10, third.ReadByte());
        }
        finally {
            ContentManager.Resources.TryRemove(path, out _);
        }
    }

    [Fact]
    public void DefaultSnapshotCopiesOnlyTheStreamWindowAndSurvivesReplacement() {
        byte[] bytes = [0, 25, 50, 75, 0];
        using ContentInfo content = new("Tests/Resource.bin");
        content.SetContentStream(new MemoryStream(bytes, 1, 3, writable: true, publiclyVisible: true));
        bytes[1] = 100;
        byte[] copy = content.CopyBytes();
        copy[0] = 200;
        using Stream oldView = content.OpenRead();
        Assert.Equal(25, oldView.ReadByte());
        content.SetContentStream(new MemoryStream(new byte[] { 90 }, writable: false));
        using Stream current = content.OpenRead();
        content.Dispose();

        Assert.Equal(50, oldView.ReadByte());
        Assert.Equal(75, oldView.ReadByte());
        Assert.Equal(-1, oldView.ReadByte());
        Assert.Equal(90, current.ReadByte());
        Assert.Throws<ObjectDisposedException>(content.OpenRead);
    }

    [Fact]
    public void BufferOwnershipTransferDoesNotCopyTheAsset() {
        byte[] bytes = new byte[256 * 1024];
        using ContentInfo content = new("Tests/Owned.bin");
        using MemoryStream input = new(bytes, 9, bytes.Length - 18, writable: true, publiclyVisible: true);
        long before = GC.GetAllocatedBytesForCurrentThread();
        content.SetContentStream(input, takeBufferOwnership: true);
        using Stream opened = content.OpenRead();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(bytes.Length - 18, opened.Length);
        Assert.InRange(allocated, 0, 64 * 1024);
    }
}