namespace Engine {
    public struct Line2 : IEquatable<Line2> {
        public Vector2 Normal;

        public float D;

        public Line2(Vector2 normal, float d) {
            Normal = normal;
            D = d;
        }

        public Line2(Vector2 p1, Vector2 p2) {
            Normal = Vector2.Normalize(new Vector2(p1.Y - p2.Y, p2.X - p1.X));
            D = 0f - Vector2.Dot(Normal, p1);
        }

        public Line2(float x, float y, float d) : this(new Vector2(x, y), d) { }

        public override readonly bool Equals(object obj) => obj is Line2 line && Equals(line);

        public readonly bool Equals(Line2 other) => Normal == other.Normal && D == other.D;

        public override readonly int GetHashCode() => HashCode.Combine(Normal, D);

        public override readonly string ToString() => $"{Normal.X},{Normal.Y},{D}";

        public readonly float SignedDistance(Vector2 p) => Vector2.Dot(Normal, p) + D;

        public static Line2 Normalize(Line2 l) {
            float length = l.Normal.Length();
            if (length > 0f) {
                float inverseLength = 1f / length;
                return new Line2(l.Normal * inverseLength, l.D * inverseLength);
            }
            return new Line2(Vector2.UnitX, 0f);
        }

        public static Vector2? Intersection(Line2 l1, Line2 l2) {
            double determinant = (double)l1.Normal.Y * l2.Normal.X - (double)l1.Normal.X * l2.Normal.Y;
            if (determinant == 0d || !double.IsFinite(determinant)) {
                return null;
            }
            float x = (float)(((double)l2.Normal.Y * l1.D - (double)l1.Normal.Y * l2.D) / determinant);
            float y = (float)(((double)l1.Normal.X * l2.D - (double)l2.Normal.X * l1.D) / determinant);
            return float.IsFinite(x) && float.IsFinite(y) ? new Vector2(x, y) : null;
        }

        public static bool operator ==(Line2 l1, Line2 l2) => l1.Equals(l2);

        public static bool operator !=(Line2 l1, Line2 l2) => !l1.Equals(l2);
    }
}
