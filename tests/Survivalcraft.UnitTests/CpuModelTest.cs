using Engine;
using Engine.Graphics;
using Engine.Media;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class CpuModelTest {
    [Fact]
    public void CollisionMeshKeepsItsSourceWithoutAllocatingGraphicsBuffers() {
        BoundingBox bounds = new(Vector3.Zero, Vector3.One);
        VertexDeclaration declaration = new(new VertexElement(0, VertexElementFormat.Vector3, VertexElementSemantic.Position));
        byte[] vertices = new byte[declaration.VertexStride * 3];
        byte[] indices = [0, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0];
        ModelData data = new() {
            Bones = [new ModelBoneData { Name = "Root", ParentBoneIndex = -1, Transform = Matrix.Identity }],
            Buffers = [new ModelBuffersData { VertexDeclaration = declaration, Vertices = vertices, Indices = indices }],
            Meshes = [new ModelMeshData {
                Name = "Collision",
                ParentBoneIndex = 0,
                BoundingBox = bounds,
                MeshParts = [new ModelMeshPartData { IndicesCount = 3, BoundingBox = bounds }]
            }]
        };

        using Model model = Model.LoadCpu(data);
        ModelMesh mesh = model.FindMesh("Collision", throwIfNotFound: true);
        ModelMeshPart part = Assert.Single(mesh.MeshParts);

        Assert.Equal(bounds, mesh.BoundingBox);
        Assert.Same(vertices, part.VertexBuffer.Tag);
        Assert.Same(indices, part.IndexBuffer.Tag);
        Assert.Equal(0, part.VertexBuffer.GetGpuMemoryUsage());
        Assert.Equal(0, part.IndexBuffer.GetGpuMemoryUsage());
        Assert.DoesNotContain(part.VertexBuffer, GraphicsResource.RegisteredResources);
        Assert.DoesNotContain(part.IndexBuffer, GraphicsResource.RegisteredResources);
    }
}
