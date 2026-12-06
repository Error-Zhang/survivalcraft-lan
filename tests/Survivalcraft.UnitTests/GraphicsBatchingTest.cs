using Engine;
using Engine.Graphics;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class GraphicsBatchingTest {
    [Fact]
    public void NewLowerLayerPreservesOrderOfExistingBatches() {
        BasePrimitivesRenderer<FlatBatch3D, TexturedBatch3D, FontBatch3D> renderer = new();
        FlatBatch3D[] existing = Enumerable.Range(0, 25)
            .Select(_ => renderer.FindFlatBatch(1, DepthStencilState.Default, RasterizerState.CullNoneScissor, new BlendState()))
            .ToArray();
        FlatBatch3D first = renderer.FindFlatBatch(int.MinValue, DepthStencilState.Default, RasterizerState.CullNoneScissor, BlendState.AlphaBlend);

        Assert.Equal<BaseBatch>([first, ..existing], renderer.GetBatchesInDrawOrder());
    }

    [Fact]
    public void TexturedBatchCanAppendItselfExactlyOnce() {
        TexturedBatch2D batch = new();
        batch.QueueQuad(Vector2.Zero, Vector2.One, 0f, Vector2.Zero, Vector2.One, Color.White);

        batch.QueueBatch(batch);

        Assert.Equal(8, batch.TriangleVertices.Count);
        Assert.Equal(12, batch.TriangleIndices.Count);
        for (int i = 0; i < 6; i++) {
            Assert.Equal(batch.TriangleIndices[i] + 4, batch.TriangleIndices[i + 6]);
        }
    }
}
