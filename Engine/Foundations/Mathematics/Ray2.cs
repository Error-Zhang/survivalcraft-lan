namespace Engine {
    public struct Ray2 : IEquatable<Ray2> {
        public Vector2 Position;

        public Vector2 Direction;

        public Ray2(Vector2 position, Vector2 direction) {
            Position = position;
            Direction = direction;
        }

        public override bool Equals(object obj) => obj is Ray2 && Equals((Ray2)obj);

        public override int GetHashCode() => Position.GetHashCode() + Direction.GetHashCode();

        public override string ToString() => $"{Position.ToString()},{Direction.ToString()}";

        public bool Equals(Ray2 other) => Position == other.Position && Direction == other.Direction;

        public float? Intersection(BoundingRectangle rectangle) {
            double entry = 0d;
            double exit = double.PositiveInfinity;
            if (!RayIntersections.ClipAxis(Position.X, Direction.X, rectangle.Min.X, rectangle.Max.X, ref entry, ref exit)
                || !RayIntersections.ClipAxis(Position.Y, Direction.Y, rectangle.Min.Y, rectangle.Max.Y, ref entry, ref exit)) {
                return null;
            }
            return RayIntersections.ToFiniteParameter(entry);
        }

        public float? Intersection(BoundingCircle circle) => RayIntersections.Round(
            new Vector3(Position, 0f),
            new Vector3(Direction, 0f),
            new Vector3(circle.Center, 0f),
            circle.Radius
        );

        public Vector2 Sample(float distance) => Position + Direction * distance;

        public static Ray2 Transform(Ray2 r, Matrix m) {
            Transform(ref r, ref m, out Ray2 result);
            return result;
        }

        public static void Transform(ref Ray2 r, ref Matrix m, out Ray2 result) {
            Vector2.Transform(ref r.Position, ref m, out result.Position);
            Vector2.TransformNormal(ref r.Direction, ref m, out result.Direction);
        }

        public static bool operator ==(Ray2 a, Ray2 b) => a.Equals(b);

        public static bool operator !=(Ray2 a, Ray2 b) => !a.Equals(b);
    }
}