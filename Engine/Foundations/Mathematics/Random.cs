using System.Diagnostics;
using System.Numerics;
using System.Threading;

namespace Engine {
    public class Random {
        const float FloatDivisor = 2.147484E+09f;

        static int s_seed = unchecked((int)(Stopwatch.GetTimestamp() + DateTime.UtcNow.Ticks));

        uint m_s0;

        uint m_s1;

        public ulong State {
            get => ((ulong)m_s1 << 32) | m_s0;
            set {
                m_s0 = (uint)value;
                m_s1 = (uint)(value >> 32);
            }
        }

        public Random() : this(Interlocked.Increment(ref s_seed)) { }

        public Random(int seed) : this(GetSeedState(seed)) { }

        protected Random(ulong state) => State = state;

        public virtual void Seed() {
            Seed(Interlocked.Increment(ref s_seed));
        }

        public virtual void Seed(int seed) => State = GetSeedState(seed);

        static ulong GetSeedState(int seed) =>
            ((ulong)unchecked((uint)(seed + 324508639)) << 32) | unchecked((uint)(seed + 42817));

        public int Sign() => (int)((UInt() & 1) * 2 - 1);

        public bool Bool() => (UInt() & 1) != 0;

        public bool Bool(float probability) => Float() < probability;

        public uint UInt() {
            uint state = m_s0;
            uint mixed = m_s1 ^ state;
            m_s0 = BitOperations.RotateLeft(state, 26) ^ mixed ^ (mixed << 9);
            m_s1 = BitOperations.RotateLeft(mixed, 13);
            return unchecked(BitOperations.RotateLeft(state * 2654435771u, 5) * 5);
        }

        public int Int() => (int)(UInt() & 0x7FFFFFFF);

        public int Int(int bound) => (int)(Int() * (long)bound / 2147483648u);

        public int Int(int min, int max) => (int)(min + Int() * ((long)max - min + 1) / 2147483648u);

        public float Float() => Int() / FloatDivisor;

        public float Float(float min, float max) => min + Float() * (max - min);

        public float NormalFloat(float mean, float stddev) {
            // 对数的自变量至少取生成器可给出的最小正值。
            float sample = Math.Max(Float(), 1f / FloatDivisor);
            bool lowerHalf = sample < 0.5f;
            float t = MathUtils.Sqrt(-2f * MathUtils.Log(lowerHalf ? sample : 1f - sample));
            float numerator = 0.32223243f + t * (1f + t * (0.3422421f + t * (0.020423122f + t * 4.536422E-05f)));
            float denominator = 0.09934846f + t * (0.58858156f + t * (0.5311035f + t * (0.10353775f + t * 0.00385607f)));
            float offset = stddev * (numerator / denominator - t);
            return lowerHalf ? mean + offset : mean - offset;
        }

        public Vector2 Vector2() {
            float x;
            float z;
            float xSquared;
            float zSquared;
            float lengthSquared;
            do {
                x = 2f * Float() - 1f;
                z = 2f * Float() - 1f;
                xSquared = x * x;
                zSquared = z * z;
                lengthSquared = xSquared + zSquared;
            }
            while (lengthSquared is <= 0f or >= 1f);
            float inverseLengthSquared = 1f / lengthSquared;
            return new Vector2((xSquared - zSquared) * inverseLengthSquared, 2f * x * z * inverseLengthSquared);
        }

        public Vector2 Vector2(float length) => Engine.Vector2.Normalize(Vector2()) * length;

        public Vector2 Vector2(float minLength, float maxLength) => Engine.Vector2.Normalize(Vector2()) * Float(minLength, maxLength);

        public Vector3 Vector3() {
            float x;
            float y;
            float lengthSquared;
            do {
                x = 2f * Float() - 1f;
                y = 2f * Float() - 1f;
                lengthSquared = x * x + y * y;
            }
            while (lengthSquared is <= 0f or >= 1f);
            float scale = MathUtils.Sqrt(1f - lengthSquared);
            return new Vector3(2f * x * scale, 2f * y * scale, 1f - 2f * lengthSquared);
        }

        public Vector3 Vector3(float length) => Engine.Vector3.Normalize(Vector3()) * length;

        public Vector3 Vector3(float minLength, float maxLength) => Engine.Vector3.Normalize(Vector3()) * Float(minLength, maxLength);

    }
}
