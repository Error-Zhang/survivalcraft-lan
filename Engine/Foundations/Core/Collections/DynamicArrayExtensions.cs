namespace Engine;

public static class DynamicArrayExtensions {
    public static DynamicArray<T> ToDynamicArray<T>(this IEnumerable<T> source) => new(source);
}
