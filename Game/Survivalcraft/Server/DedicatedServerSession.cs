using System;
using System.Linq;
using System.Net;
using Engine;
using Game.Network;
using Survivalcraft.Authoritative;
using Survivalcraft.Authoritative.Contracts;
using Survivalcraft.Multiplayer;

namespace Game;

public sealed class DedicatedServerSession : IAuthoritativeServerSession {
    readonly NetworkServer m_server;
    readonly ServerAutosaveScheduler m_autosave;
    readonly AuthoritativeWorldContext m_authoritativeWorld;
    bool m_disposed;

    public int Port => m_server.Port;

    public AuthoritativeWorldContext AuthoritativeWorld => m_authoritativeWorld;

    DedicatedServerSession(NetworkServer server, ServerAutosaveScheduler autosave, AuthoritativeWorldContext authoritativeWorld) {
        m_server = server;
        m_autosave = autosave;
        m_authoritativeWorld = authoritativeWorld;
    }

    public static DedicatedServerSession Start(
        string worldName,
        IPAddress listenAddress,
        int port,
        TimeSpan autosaveInterval) {
        ArgumentException.ThrowIfNullOrWhiteSpace(worldName);
        ArgumentNullException.ThrowIfNull(listenAddress);
        ArgumentOutOfRangeException.ThrowIfNegative(port);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, ushort.MaxValue);
        if (GameManager.Project != null || !GameRuntimeServices.TryEnterHeadlessMode()) {
            throw new InvalidOperationException("此进程已有一个运行中的世界。");
        }

        NetworkServer server = new();
        try {
            // 端口可用后才打开存档。世界加载成功前不处理接入请求。
            server.Start(port, listenAddress);
            DedicatedServerBootstrap.Initialize();
            WorldInfo world = WorldsManager.ReadWorldInfos().SingleOrDefault(info =>
                string.Equals(info.WorldSettings.Identity.Name, worldName, StringComparison.Ordinal));
            world ??= WorldsManager.CreateWorld(new WorldSettings { Identity = { Name = worldName } });
            GameManager.LoadProject(world);

            NetworkManager.NetworkServer = server;
            return new DedicatedServerSession(
                server,
                new ServerAutosaveScheduler(autosaveInterval),
                new AuthoritativeWorldContext(world.WorldSettings.Identity, GameRuntimeServices.Application.Configuration));
        }
        catch {
            try {
                try {
                    server.Stop();
                }
                finally {
                    GameManager.DisposeProject();
                }
            }
            catch (Exception cleanupError) {
                Log.Error(cleanupError);
            }
            finally {
                GameRuntimeServices.ExitHeadlessMode();
            }
            throw;
        }
    }

    public void Tick(float dt) {
        ObjectDisposedException.ThrowIf(m_disposed, this);
        NetworkManager.Update();
        if (GameManager.Project == null || !m_server.IsRunning) {
            throw new InvalidOperationException("世界或 UDP 监听已停止。");
        }
        m_authoritativeWorld.Advance(dt);
        GameManager.UpdateProject(dt);
        if (m_autosave.Advance(dt)) {
            GameManager.SaveProject(waitForCompletion: false);
        }
    }

    public void Dispose() {
        if (m_disposed) {
            return;
        }
        m_disposed = true;
        try {
            try {
                NetworkManager.Stop();
            }
            finally {
                GameManager.SaveProject(waitForCompletion: true);
            }
        }
        finally {
            try {
                GameManager.DisposeProject();
            }
            finally {
                GameRuntimeServices.ExitHeadlessMode();
            }
        }
    }
}
