using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

/// <summary>
/// 为不需要窗口的游戏测试提供一个明确的无窗口运行时范围。
/// </summary>
public sealed class HeadlessTestScope : IDisposable {
    bool m_ownsHeadlessMode;

    public HeadlessTestScope() {
        if (!GameRuntimeServices.TryEnterHeadlessMode()) {
            throw new InvalidOperationException("无法独占游戏无窗口运行时。");
        }
        m_ownsHeadlessMode = true;
    }

    public void Dispose() {
        if (m_ownsHeadlessMode) {
            m_ownsHeadlessMode = false;
            GameRuntimeServices.ExitHeadlessMode();
        }
    }
}

/// <summary>
/// 无窗口运行时使用全局状态，因此使用范围的测试不与其他同类测试并发运行。
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HeadlessRuntimeCollection : ICollectionFixture<HeadlessTestScope> {
    public const string Name = "Headless runtime";
}
