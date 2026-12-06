namespace Engine.Graphics;

public static class BufferFormats {
    public static int GetSize(this IndexFormat format) => format switch {
        IndexFormat.SixteenBits => sizeof(ushort),
        IndexFormat.ThirtyTwoBits => sizeof(uint),
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };

    public static string GetSemanticString(this VertexElementSemantic semantic) => semantic switch {
        VertexElementSemantic.Position => "POSITION",
        VertexElementSemantic.Color => "COLOR",
        VertexElementSemantic.Normal => "NORMAL",
        VertexElementSemantic.Tangent => "TANGENT",
        VertexElementSemantic.TextureCoordinate => "TEXCOORD",
        VertexElementSemantic.TextureCoordinate0 => "TEXCOORD0",
        VertexElementSemantic.TextureCoordinate1 => "TEXCOORD1",
        VertexElementSemantic.TextureCoordinate2 => "TEXCOORD2",
        VertexElementSemantic.TextureCoordinate3 => "TEXCOORD3",
        VertexElementSemantic.TextureCoordinate4 => "TEXCOORD4",
        VertexElementSemantic.TextureCoordinate5 => "TEXCOORD5",
        VertexElementSemantic.TextureCoordinate6 => "TEXCOORD6",
        VertexElementSemantic.TextureCoordinate7 => "TEXCOORD7",
        VertexElementSemantic.Instance => "INSTANCE",
        VertexElementSemantic.BlendIndices => "BLENDINDICES",
        VertexElementSemantic.BlendWeights => "BLENDWEIGHTS",
        _ => throw new ArgumentOutOfRangeException(nameof(semantic))
    };

    public static int GetPrimitivesCount(this PrimitiveType primitive, int indexCount) {
        ArgumentOutOfRangeException.ThrowIfNegative(indexCount);
        return primitive switch {
            PrimitiveType.LineList => indexCount / 2,
            PrimitiveType.LineStrip => Math.Max(indexCount - 1, 0),
            PrimitiveType.TriangleList => indexCount / 3,
            PrimitiveType.TriangleStrip => Math.Max(indexCount - 2, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(primitive))
        };
    }

    public static int GetElementsCount(this VertexElementFormat format) => Describe(format).Count;

    public static int GetElementSize(this VertexElementFormat format) => Describe(format).ElementSize;

    public static int GetSize(this VertexElementFormat format) {
        (int count, int elementSize) = Describe(format);
        return count * elementSize;
    }

    static (int Count, int ElementSize) Describe(VertexElementFormat format) => format switch {
        VertexElementFormat.Single => (1, sizeof(float)),
        VertexElementFormat.Vector2 => (2, sizeof(float)),
        VertexElementFormat.Vector3 => (3, sizeof(float)),
        VertexElementFormat.Vector4 => (4, sizeof(float)),
        VertexElementFormat.Byte4 or VertexElementFormat.NormalizedByte4 => (4, sizeof(byte)),
        VertexElementFormat.Short2 or VertexElementFormat.NormalizedShort2 => (2, sizeof(short)),
        VertexElementFormat.Short4 or VertexElementFormat.NormalizedShort4 => (4, sizeof(short)),
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };
}
