using Engine.Media;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class GltfExternalResourcesTest {
    const string Document =
        """
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [{ "nodes": [0] }],
          "nodes": [{ "name": "Triangle", "mesh": 0 }],
          "meshes": [{ "primitives": [{ "attributes": { "POSITION": 0, "TEXCOORD_0": 1 }, "material": 0 }] }],
          "buffers": [{ "uri": "triangle%20mesh.bin", "byteLength": 60 }],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 36, "target": 34962 },
            { "buffer": 0, "byteOffset": 36, "byteLength": 24, "target": 34962 }
          ],
          "accessors": [
            { "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3", "min": [0, 0, 0], "max": [1, 1, 0] },
            { "bufferView": 1, "componentType": 5126, "count": 3, "type": "VEC2" }
          ],
          "images": [{ "uri": "texture%20image.png" }],
          "textures": [{ "source": 0 }],
          "materials": [{ "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } } }]
        }
        """;

    static readonly byte[] s_png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+qm3sAAAAASUVORK5CYII="
    );

    [Fact]
    public void FileLoadResolvesSiblingsAndKeepsTheContentResolverInstalled() {
        string directory = "glTF resources " + Guid.NewGuid().ToString("N");
        string modelPath = Path.Join(directory, "triangle.gltf");
        string bufferPath = Path.Join(directory, "triangle mesh.bin");
        string texturePath = Path.Join(directory, "texture image.png");
        Func<string, Stream> installed = _ => throw new InvalidOperationException("A file load accessed the content resolver.");
        Func<string, Stream> prior = GltfLoader.LoadExternalStreamCallback;

        Directory.CreateDirectory(directory);
        try {
            File.WriteAllText(modelPath, Document);
            File.WriteAllBytes(bufferPath, MakeGeometry());
            File.WriteAllBytes(texturePath, s_png);
            GltfLoader.LoadExternalStreamCallback = installed;

            ModelData model = GltfLoader.LoadFromFile(modelPath);

            VerifyTriangle(model);
            Assert.Same(installed, GltfLoader.LoadExternalStreamCallback);
            using Stream released = File.Open(bufferPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Assert.Equal(60, released.Length);
        }
        finally {
            GltfLoader.LoadExternalStreamCallback = prior;
            File.Delete(texturePath);
            File.Delete(bufferPath);
            File.Delete(modelPath);
            Directory.Delete(directory);
        }
    }

    [Fact]
    public void StreamLoadBorrowsResourcesAndHandlesShortForwardReadsAndOffsets() {
        using ForwardReadStream document = new(System.Text.Encoding.UTF8.GetBytes(Document));
        using ForwardReadStream geometry = new(MakeGeometry());
        using MemoryStream texture = new([9, 8, 7, 6, .. s_png]);
        texture.Position = 4;
        Func<string, Stream> prior = GltfLoader.LoadExternalStreamCallback;

        try {
            GltfLoader.LoadExternalStreamCallback = path => path switch {
                "Models/Triangles/triangle mesh.bin" => geometry,
                "Models/Triangles/texture image.png" => texture,
                _ => throw new InvalidOperationException($"Unexpected resource path {path}.")
            };

            ModelData model = GltfLoader.Load(document, "Models/Triangles");

            VerifyTriangle(model);
            Assert.True(document.CanRead);
            Assert.True(geometry.CanRead);
            Assert.True(texture.CanRead);
            Assert.Equal(4, texture.Position);
        }
        finally {
            GltfLoader.LoadExternalStreamCallback = prior;
        }
    }

    static void VerifyTriangle(ModelData model) {
        Assert.Single(model.Meshes);
        Assert.Single(model.Buffers);
        Assert.NotEmpty(model.Buffers[0].Vertices);
        Assert.NotEmpty(model.Buffers[0].Indices);
        Assert.Single(model.Textures);
        Assert.Single(model.Materials);
        Assert.Equal(s_png, model.Textures[0].SourceImage.Content.ToArray());
    }

    static byte[] MakeGeometry() {
        using MemoryStream memory = new();
        using BinaryWriter writer = new(memory);
        float[] vertices = [
            0, 0, 0, 1, 0, 0, 0, 1, 0,
            0, 0, 1, 0, 0, 1
        ];
        foreach (float value in vertices) {
            writer.Write(value);
        }
        return memory.ToArray();
    }

    sealed class ForwardReadStream(byte[] bytes) : Stream {
        readonly MemoryStream m_stream = new(bytes);
        public override bool CanRead => m_stream.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => m_stream.Read(buffer, offset, Math.Min(count, 3));
        public override int Read(Span<byte> buffer) => m_stream.Read(buffer[..Math.Min(buffer.Length, 3)]);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() { }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                m_stream.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
