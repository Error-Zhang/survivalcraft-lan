namespace Engine {
    public struct Ray3 : IEquatable<Ray3> {
        public Vector3 Position;

        public Vector3 Direction;

        public Ray3(Vector3 position, Vector3 direction) {
            Position = position;
            Direction = direction;
        }

        public override bool Equals(object obj) => obj is Ray3 && Equals((Ray3)obj);

        public override int GetHashCode() => Position.GetHashCode() + Direction.GetHashCode();

        public override string ToString() => $"{Position.ToString()},{Direction.ToString()}";

        public bool Equals(Ray3 other) => Position == other.Position && Direction == other.Direction;

        public float? Intersection(BoundingBox box) {
            double entry = 0d;
            double exit = double.PositiveInfinity;
            if (!RayIntersections.ClipAxis(Position.X, Direction.X, box.Min.X, box.Max.X, ref entry, ref exit)
                || !RayIntersections.ClipAxis(Position.Y, Direction.Y, box.Min.Y, box.Max.Y, ref entry, ref exit)
                || !RayIntersections.ClipAxis(Position.Z, Direction.Z, box.Min.Z, box.Max.Z, ref entry, ref exit)) {
                return null;
            }
            return RayIntersections.ToFiniteParameter(entry);
        }

        public float? Intersection(BoundingSphere sphere) =>
            RayIntersections.Round(Position, Direction, sphere.Center, sphere.Radius);

        public float? Intersection(Plane plane) {
            double denominator = RayIntersections.Dot(Direction, plane.Normal);
            if (denominator == 0d || !double.IsFinite(denominator)) {
                return null;
            }
            // 平面求交保留有符号参数，调用方据此决定是否接受射线后方的交点。
            return RayIntersections.ToFiniteParameter(-(RayIntersections.Dot(Position, plane.Normal) + plane.D) / denominator);
        }

        public Vector3 Sample(float distance) => Position + Direction * distance;

        public static Ray3 Transform(Ray3 r, Matrix m) {
            Transform(ref r, ref m, out Ray3 result);
            return result;
        }

        public static void Transform(ref Ray3 r, ref Matrix m, out Ray3 result) {
            Vector3.Transform(ref r.Position, ref m, out result.Position);
            Vector3.TransformNormal(ref r.Direction, ref m, out result.Direction);
        }

        public static bool operator ==(Ray3 a, Ray3 b) => a.Equals(b);

        public static bool operator !=(Ray3 a, Ray3 b) => !a.Equals(b);
    }
}