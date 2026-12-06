namespace Engine.Graphics;

public static class ShaderParameterFormats {
    public static int GetSize(this ShaderParameterType type) => type switch {
        ShaderParameterType.Float or ShaderParameterType.Int => 4,
        ShaderParameterType.Vector2 or ShaderParameterType.IntVec2 => 8,
        ShaderParameterType.Vector3 or ShaderParameterType.IntVec3 => 12,
        ShaderParameterType.Vector4 or ShaderParameterType.IntVec4 => 16,
        ShaderParameterType.Matrix => 64,
        ShaderParameterType.Matrix3 => 36,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}
