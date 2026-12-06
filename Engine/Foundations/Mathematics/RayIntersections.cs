using System.Runtime.CompilerServices;

namespace Engine;

static class RayIntersections {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool ClipAxis(float origin, float direction, float min, float max, ref double entry, ref double exit) {
        if (!(min <= max) || !float.IsFinite(min) || !float.IsFinite(max)
            || !float.IsFinite(origin) || !float.IsFinite(direction)) {
            return false;
        }
        if (direction == 0f) {
            return origin >= min && origin <= max;
        }

        double inverse = 1d / direction;
        double near = ((double)min - origin) * inverse;
        double far = ((double)max - origin) * inverse;
        if (direction < 0f) {
            (near, far) = (far, near);
        }
        // 每个轴都要保留已有交集的入口和出口，边界接触也算命中。
        if (near > entry) {
            entry = near;
        }
        if (far < exit) {
            exit = far;
        }
        return entry <= exit;
    }

    public static float? Round(Vector3 origin, Vector3 direction, Vector3 center, float radius) {
        if (!IsFinite(origin) || !IsFinite(direction) || !IsFinite(center) || !float.IsFinite(radius) || radius < 0f) {
            return null;
        }

        double offsetX = (double)center.X - origin.X;
        double offsetY = (double)center.Y - origin.Y;
        double offsetZ = (double)center.Z - origin.Z;
        double radiusSquared = (double)radius * radius;
        double distanceSquared = offsetX * offsetX + offsetY * offsetY + offsetZ * offsetZ;
        if (distanceSquared <= radiusSquared) {
            return 0f;
        }

        double projection = offsetX * direction.X + offsetY * direction.Y + offsetZ * direction.Z;
        if (projection <= 0d) {
            return null;
        }
        double directionSquared = Dot(direction, direction);
        // 用叉积求垂直距离，避免远处小球的投影和平方距离相减丢失有效位。
        double perpendicularX = offsetY * direction.Z - offsetZ * direction.Y;
        double perpendicularY = offsetZ * direction.X - offsetX * direction.Z;
        double perpendicularZ = offsetX * direction.Y - offsetY * direction.X;
        double discriminant = directionSquared * radiusSquared
            - (perpendicularX * perpendicularX + perpendicularY * perpendicularY + perpendicularZ * perpendicularZ);
        if (discriminant < 0d) {
            return null;
        }

        // 返回 Sample(t) 的参数，方向无需预先归一化。
        double distance = (distanceSquared - radiusSquared) / (projection + Math.Sqrt(discriminant));
        return ToFiniteParameter(distance);
    }

    public static double Dot(Vector3 first, Vector3 second) =>
        (double)first.X * second.X + (double)first.Y * second.Y + (double)first.Z * second.Z;

    public static float? ToFiniteParameter(double number) {
        float result = (float)number;
        return float.IsFinite(result) ? result : null;
    }

    static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
