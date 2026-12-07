using Engine;
using Engine.Voxels;

namespace Game {
    public struct CellFace : IEquatable<CellFace> {
        public int X;

        public int Y;

        public int Z;

        public int Face;

        public Point3 Point {
            get => new(X, Y, Z);
            set {
                X = value.X;
                Y = value.Y;
                Z = value.Z;
            }
        }

        public CellFace(int x, int y, int z, int face) {
            X = x;
            Y = y;
            Z = z;
            Face = face;
        }

        public CellFace(Point3 point, int face) {
            X = point.X;
            Y = point.Y;
            Z = point.Z;
            Face = face;
        }

        public readonly bool TryGetAdjacentPoint(out Point3 adjacent) {
            adjacent = default;
            if (unchecked((uint)Face) >= VoxelFace.Count) {
                return false;
            }

            Point3 offset = VoxelFace.GetOffset(Face);
            long x = (long)X + offset.X;
            long y = (long)Y + offset.Y;
            long z = (long)Z + offset.Z;
            if (x is < int.MinValue or > int.MaxValue || y is < int.MinValue or > int.MaxValue || z is < int.MinValue or > int.MaxValue) {
                return false;
            }

            adjacent = new Point3((int)x, (int)y, (int)z);
            return true;
        }

        public static int OppositeFace(int face) => VoxelFace.GetOpposite(face);

        public static Point3 FaceToPoint3(int face) => VoxelFace.GetOffset(face);

        public static Vector3 FaceToVector3(int face) => VoxelFace.GetNormal(face);

        public static ReadOnlySpan<int> FaceToTangents(int face) => VoxelFace.GetTangents(face);

        public static int Point3ToFace(Point3 p, int maxFace = VoxelFace.Count - 1) => VoxelFace.FromOffset(p, maxFace);

        public static int Vector3ToFace(Vector3 v, int maxFace = VoxelFace.Count - 1) => VoxelFace.FromNormal(v, maxFace);

        public static CellFace FromAxisAndDirection(int x, int y, int z, int axis, float direction) {
            CellFace result = default;
            result.X = x;
            result.Y = y;
            result.Z = z;
            switch (axis) {
                case 0: result.Face = direction > 0f ? 1 : 3; break;
                case 1: result.Face = direction > 0f ? 4 : 5; break;
                case 2: result.Face = !(direction > 0f) ? 2 : 0; break;
            }
            return result;
        }

        public Plane CalculatePlane() {
            switch (Face) {
                case 0: return new Plane(new Vector3(0f, 0f, 1f), -(Z + 1));
                case 1: return new Plane(new Vector3(-1f, 0f, 0f), X + 1);
                case 2: return new Plane(new Vector3(0f, 0f, -1f), Z);
                case 3: return new Plane(new Vector3(1f, 0f, 0f), -X);
                case 4: return new Plane(new Vector3(0f, 1f, 0f), -(Y + 1));
                default: return new Plane(new Vector3(0f, -1f, 0f), Y);
            }
        }

        public Vector3 GetFaceCenter(float offset = 0f) => VoxelFace.GetCenter(Point, Face, offset);

        public Vector3[] GetFourVertices(float size = 1f, float offset = 0f) {
            Vector3[] vertices = new Vector3[4];
            VoxelFace.WriteQuad(Point, Face, vertices, size, offset);
            return vertices;
        }

        public Vector3[] GetSixVertices(float size = 1f, float offset = 0f) {
            Vector3[] vertices = new Vector3[6];
            VoxelFace.WriteQuad(Point, Face, vertices, size, offset);
            vertices[4] = vertices[3];
            vertices[3] = vertices[2];
            vertices[5] = vertices[0];
            return vertices;
        }

        public override int GetHashCode() => (X << 11) + (Y << 7) + (Z << 3) + Face;

        public override bool Equals(object obj) {
            if (!(obj is CellFace)) {
                return false;
            }
            return Equals((CellFace)obj);
        }

        public bool Equals(CellFace other) {
            if (other.X == X
                && other.Y == Y
                && other.Z == Z) {
                return other.Face == Face;
            }
            return false;
        }

        public override string ToString() => $"{X}, {Y}, {Z}, face {Face}";

        public static bool operator ==(CellFace c1, CellFace c2) => c1.Equals(c2);

        public static bool operator !=(CellFace c1, CellFace c2) => !c1.Equals(c2);
    }
}
