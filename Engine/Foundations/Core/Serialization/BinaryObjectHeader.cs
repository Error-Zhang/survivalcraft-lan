namespace Engine.Serialization;

internal static class BinaryObjectHeader {
    public const int Definition = 1;
    public const int HasId = 2;
    public const int HasType = 4;
    public const int IdShift = 4;
    public const int MaxId = int.MaxValue >> IdShift;
}
