namespace Engine;

public static class UnitCycle {
    public static float Normalize(float position) {
        float normalized = position - MathF.Floor(position);
        // 接近零的负数在相减后可能舍入到 1，仍须留在半开区间 [0, 1)。
        return normalized == 1f ? float.BitDecrement(1f) : normalized;
    }

    public static float Add(float position, float offset) => Normalize(position + offset);

    public static float ForwardDistance(float from, float to) => Normalize(to - from);

    public static float Distance(float first, float second) =>
        MathF.Min(ForwardDistance(first, second), ForwardDistance(second, first));

    public static float Interpolate(float from, float to, float factor = 0.5f) =>
        Add(from, ForwardDistance(from, to) * factor);

    public static bool Contains(float start, float end, float position) =>
        ForwardDistance(start, position) < ForwardDistance(start, end);
}
