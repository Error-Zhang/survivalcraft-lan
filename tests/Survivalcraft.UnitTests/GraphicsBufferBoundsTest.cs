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

    [Fact]
    public void UserDrawChecksCompleteVerticesWhenElementsAreSmallerThanTheStride() {
        using Shader shader = new();
        VertexDeclaration declaration = new(new VertexElement(VertexElementFormat.Vector3, VertexElementSemantic.Position));
        float[] vertices = new float[7];

        Display.VerifyParametersDrawUser(PrimitiveType.LineList, shader, declaration, vertices, 0, 2);
        Assert.Throws<ArgumentException>(() =>
            Display.VerifyParametersDrawUser(PrimitiveType.LineList, shader, declaration, vertices, 1, 2));
        Assert.Throws<ArgumentException>(() =>
            Display.VerifyParametersDrawUser(PrimitiveType.LineList, shader, declaration, vertices, 1, int.MaxValue));
        Assert.Throws<ArgumentException>(() =>
            Display.VerifyParametersDrawUserIndexed(PrimitiveType.LineList, shader, declaration, vertices, 0, 3, [0, 1], 0, 2));
    }

    [Fact]
    public void IndexedUserDrawChecksIndexSliceAndRequiresVerticesForNonemptyIndices() {
        using Shader shader = new();
        VertexDeclaration declaration = new(new VertexElement(VertexElementFormat.Vector3, VertexElementSemantic.Position));
        float[] vertices = new float[9];
        int[] indices = [0, 1, 2];

        Display.VerifyParametersDrawUserIndexed(PrimitiveType.LineList, shader, declaration, vertices, 1, 2, indices, 1, 2);
        Assert.Throws<ArgumentException>(() =>
            Display.VerifyParametersDrawUserIndexed(PrimitiveType.LineList, shader, declaration, vertices, 1, 2, indices, 1, int.MaxValue));
        Assert.Throws<ArgumentException>(() =>
            Display.VerifyParametersDrawUserIndexed(PrimitiveType.LineList, shader, declaration, vertices, 0, 0, indices, 1, 2));
#if DEBUG
        Assert.Throws<ArgumentException>(() =>
            Display.VerifyParametersDrawUserIndexed(PrimitiveType.LineList, shader, declaration, vertices, 1, 2, indices, 0, 2));
#endif
    }
}
