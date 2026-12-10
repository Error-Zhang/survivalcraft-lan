using System;

namespace Survivalcraft.DedicatedServer.Hosting;

/// <summary>
/// 无窗口专用服务器会话的生命周期契约。
/// </summary>
public interface IAuthoritativeServerSession : IDisposable {
    /// <summary>
    /// 会话实际监听的端口。传入零端口时由系统分配，宿主会把最终端口写入 READY 消息。
    /// </summary>
    int Port { get; }

    /// <summary>
    /// 推进一次权威世界和网络状态。
    /// </summary>
    void Tick(float deltaTime);
}
