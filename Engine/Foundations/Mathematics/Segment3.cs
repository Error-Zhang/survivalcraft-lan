namespace Engine {
    public struct Segment3 {
        public Vector3 Start;

        public Vector3 End;

        public Segment3(Vector3 start, Vector3 end) {
            Start = start;
            End = end;
        }

        public override readonly string ToString() => $"{Start.X}, {Start.Y}, {Start.Z},  {End.X}, {End.Y}, {End.Z}";

        public static float Distance(Segment3 s, Vector3 p) {
            Vector3 v = s.End - s.Start;
            Vector3 v2 = s.Start - p;
            Vector3 v3 = s.End - p;
            float num = Vector3.Dot(v2, v);
            if (num * Vector3.Dot(v3, v) <= 0f) {
                float num2 = v.LengthSquared();
                if (num2 == 0f) {
                    return Vector3.Distance(p, s.Start);
                }
                return MathF.Sqrt(Vector3.Cross(p - s.Start, v).LengthSquared() / num2);
            }
            if (!(num > 0f)) {
                return v3.Length();
            }
            return v2.Length();
        }

        public static Vector3 NearestPoint(Segment3 segment, Vector3 point) {
            double x = (double)segment.End.X - segment.Start.X;
            double y = (double)segment.End.Y - segment.Start.Y;
            double z = (double)segment.End.Z - segment.Start.Z;
            double lengthSquared = x * x + y * y + z * z;
            if (lengthSquared == 0) {
                return segment.Start;
            }

            double dot = ((double)point.X - segment.Start.X) * x
                + ((double)point.Y - segment.Start.Y) * y + ((double)point.Z - segment.Start.Z) * z;
            if (dot <= 0) {
                return segment.Start;
            }
            if (dot >= lengthSquared) {
                return segment.End;
            }
            double t = dot / lengthSquared;
            return new Vector3((float)(segment.Start.X + t * x), (float)(segment.Start.Y + t * y), (float)(segment.Start.Z + t * z));
        }
    }
}
