namespace Engine;

public class BoundingFrustum : IEquatable<BoundingFrustum> {
    const int NearPlane = 0;
    const int FarPlane = 1;
    const int LeftPlane = 2;
    const int RightPlane = 3;
    const int TopPlane = 4;
    const int BottomPlane = 5;

    readonly Plane[] m_planes = new Plane[6];
    readonly Vector3[] m_corners = new Vector3[8];
    Matrix m_viewProjection;
    bool m_cornersValid;

    public BoundingFrustum(Matrix viewProjection) => Matrix = viewProjection;

    public Plane Near => m_planes[NearPlane];
    public Plane Far => m_planes[FarPlane];
    public Plane Left => m_planes[LeftPlane];
    public Plane Right => m_planes[RightPlane];
    public Plane Top => m_planes[TopPlane];
    public Plane Bottom => m_planes[BottomPlane];

    public Matrix Matrix {
        get => m_viewProjection;
        set {
            m_viewProjection = value;
            // 齐次裁剪空间的深度范围为 [0, w]，平面法线指向视锥外侧。
            m_planes[NearPlane] = Normalize(-value.M13, -value.M23, -value.M33, -value.M43);
            m_planes[FarPlane] = Normalize(-value.M14 + value.M13, -value.M24 + value.M23,
                -value.M34 + value.M33, -value.M44 + value.M43);
            m_planes[LeftPlane] = Normalize(-value.M14 - value.M11, -value.M24 - value.M21,
                -value.M34 - value.M31, -value.M44 - value.M41);
            m_planes[RightPlane] = Normalize(-value.M14 + value.M11, -value.M24 + value.M21,
                -value.M34 + value.M31, -value.M44 + value.M41);
            m_planes[TopPlane] = Normalize(-value.M14 + value.M12, -value.M24 + value.M22,
                -value.M34 + value.M32, -value.M44 + value.M42);
            m_planes[BottomPlane] = Normalize(-value.M14 - value.M12, -value.M24 - value.M22,
                -value.M34 - value.M32, -value.M44 - value.M42);
            m_cornersValid = false;
        }
    }

    public ReadOnlyList<Vector3> Corners {
        get {
            if (!m_cornersValid) {
                CacheCornerPair(Near, Left, 0, 3);
                CacheCornerPair(Right, Near, 1, 2);
                CacheCornerPair(Left, Far, 4, 7);
                CacheCornerPair(Far, Right, 5, 6);
                m_cornersValid = true;
            }
            return new ReadOnlyList<Vector3>(m_corners);
        }
    }

    void CacheCornerPair(Plane first, Plane second, int topIndex, int bottomIndex) {
        Ray3 edge = ComputeIntersectionLine(first, second);
        m_corners[topIndex] = ComputeIntersection(Top, edge);
        m_corners[bottomIndex] = ComputeIntersection(Bottom, edge);
    }

    static Plane Normalize(float x, float y, float z, float distance) {
        Vector3 normal = new(x, y, z);
        float length = normal.Length();
        return length > 0f ? new Plane(normal / length, distance / length) : default;
    }

    public bool Intersection(Vector3 point) {
        foreach (Plane plane in m_planes) {
            if (Vector3.Dot(plane.Normal, point) + plane.D > 0f) {
                return false;
            }
        }
        return true;
    }

    public bool Intersection(BoundingSphere sphere) {
        foreach (Plane plane in m_planes) {
            if (Vector3.Dot(plane.Normal, sphere.Center) + plane.D > sphere.Radius) {
                return false;
            }
        }
        return true;
    }

    public bool Intersection(BoundingBox box) {
        foreach (Plane plane in m_planes) {
            Vector3 normal = plane.Normal;
            Vector3 nearest = new(
                normal.X > 0f ? box.Min.X : box.Max.X,
                normal.Y > 0f ? box.Min.Y : box.Max.Y,
                normal.Z > 0f ? box.Min.Z : box.Max.Z);
            if (Vector3.Dot(normal, nearest) + plane.D > 0f) {
                return false;
            }
        }
        return true;
    }

    public bool Equals(BoundingFrustum other) => other is not null && m_viewProjection == other.m_viewProjection;

    public override bool Equals(object obj) => obj is BoundingFrustum other && Equals(other);

    public override int GetHashCode() => m_viewProjection.GetHashCode();

    public override string ToString() => m_viewProjection.ToString();

    public static bool operator ==(BoundingFrustum first, BoundingFrustum second) => Equals(first, second);

    public static bool operator !=(BoundingFrustum first, BoundingFrustum second) => !Equals(first, second);

    public static Vector3 ComputeIntersection(Plane plane, Ray3 ray) {
        float distance = (-plane.D - Vector3.Dot(plane.Normal, ray.Position)) / Vector3.Dot(plane.Normal, ray.Direction);
        return ray.Position + ray.Direction * distance;
    }

    public static Ray3 ComputeIntersectionLine(Plane first, Plane second) {
        Vector3 direction = Vector3.Cross(first.Normal, second.Normal);
        Vector3 position = Vector3.Cross(-first.D * second.Normal + second.D * first.Normal, direction)
            / direction.LengthSquared();
        return new Ray3(position, direction);
    }
}
