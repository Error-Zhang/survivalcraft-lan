using Engine.Graphics;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class GraphicsBufferBoundsTest {
    [Fact]
    public void VertexBufferRejectsCapacityOverflowBeforeNativeAllocation() {
        VertexDeclaration declaration = new(new VertexElement(VertexElementFormat.Vector3, VertexElementSemantic.Position));

        Assert.Throws<ArgumentOutOfRangeException>(() => new VertexBuffer(declaration, int.MaxValue / declaration.VertexStride + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VertexBuffer(declaration, 0));
    }

    [Fact]
    public void IndexBufferRejectsCapacityOverflowBeforeNativeAllocation() {
        Assert.Throws<ArgumentOutOfRangeException>(() => new IndexBuffer(IndexFormat.ThirtyTwoBits, int.MaxValue / sizeof(uint) + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new IndexBuffer(IndexFormat.SixteenBits, 0));
    }

    [Fact]
    public void VertexDeclarationRejectsOverflowingElementEnd() {
        VertexElement element = new(int.MaxValue, VertexElementFormat.Single, VertexElementSemantic.Position);

        Assert.Throws<OverflowException>(() => new VertexDeclaration(element));
    }

    [Fact]
    public void UniformBufferRejectsNegativeBindingBeforeNativeAllocation() {
        Assert.Throws<ArgumentOutOfRangeException>(() => new UniformBuffer<int>(-1));
    }
}
