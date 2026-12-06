using System.Diagnostics;
using Engine;

namespace Game;

public sealed class Random : Engine.Random {
    static int s_nextSeed = unchecked((int)(Stopwatch.GetTimestamp() + DateTime.UtcNow.Ticks));

    public Random() : this(TakeSeed()) { }

    public Random(int seed) : base(GetSeedState(seed)) { }

    public override void Seed() => Seed(TakeSeed());

    public override void Seed(int seed) => State = GetSeedState(seed);

    internal static void ResetSeedSequence(int seed) => Interlocked.Exchange(ref s_nextSeed, seed);

    static int TakeSeed() => unchecked(Interlocked.Increment(ref s_nextSeed) - 1);

    // 世界生成使用固定种子映射，以便不同宿主生成同一片地形。
    static ulong GetSeedState(int seed) =>
        ((ulong)MathUtils.Hash(unchecked((uint)(seed + 1))) << 32) | MathUtils.Hash(unchecked((uint)seed));
}
