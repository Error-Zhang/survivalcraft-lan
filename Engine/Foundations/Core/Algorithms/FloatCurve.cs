using Engine.Serialization;

namespace Engine {
    public readonly struct FloatCurve {
        [HumanReadableConverter(typeof(FloatCurve))]
        public class HumanReadableConverter : IHumanReadableConverter {
            public string ConvertToString(object value) =>
                Engine.Serialization.HumanReadableConverter.ValuesListToString('|', ((FloatCurve)value).m_points ?? []);

            public object ConvertFromString(Type type, string data) =>
                new FloatCurve(Engine.Serialization.HumanReadableConverter.ValuesListFromString<Vector2>('|', data));
        }

        readonly Vector2[] m_points;

        public FloatCurve(params Vector2[] points) {
            ArgumentNullException.ThrowIfNull(points);
            m_points = points.ToArray();
            for (int index = 0; index < m_points.Length; index++) {
                if (!float.IsFinite(m_points[index].X) || (index > 0 && m_points[index].X < m_points[index - 1].X)) {
                    throw new ArgumentException("曲线控制点的横坐标须按非降序排列。", nameof(points));
                }
            }
        }

        public float Sample(float x) {
            ReadOnlySpan<Vector2> points = m_points;
            if (points.IsEmpty) {
                return 0f;
            }
            int first = 0;
            int end = points.Length;
            while (first < end) {
                int middle = first + (end - first) / 2;
                if (x < points[middle].X) {
                    end = middle;
                }
                else {
                    first = middle + 1;
                }
            }
            if (first == points.Length) {
                return points[^1].Y;
            }
            if (first == 0) {
                return points[0].Y;
            }
            Vector2 left = points[first - 1];
            Vector2 right = points[first];
            return MathUtils.Lerp(left.Y, right.Y, MathUtils.LinearStep(left.X, right.X, x));
        }
    }
}
