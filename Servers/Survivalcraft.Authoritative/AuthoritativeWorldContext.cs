using System;
using Survivalcraft.Simulation;
using Survivalcraft.Simulation.Configuration;

namespace Survivalcraft.Authoritative;

/// <summary>
/// 权威世界的无窗口运行上下文。
/// </summary>
public sealed class AuthoritativeWorldContext {
    public WorldConfiguration World { get; }

    public WorldIdentity Identity => World.Identity;

    public RuntimeConfigurationSnapshot Configuration { get; }

    public ulong Tick { get; private set; }

    public double SimulationTime { get; private set; }

    public AuthoritativeWorldContext(WorldConfiguration world, RuntimeConfigurationSnapshot configuration) {
        World = world ?? throw new ArgumentNullException(nameof(world));
        Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        Configuration.Validate();
    }

    /// <summary>
    /// 推进一次权威模拟时钟，时间来源由宿主的 Tick 提供。
    /// </summary>
    public void Advance(float deltaTime) {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f) {
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        }
        Tick++;
        SimulationTime += deltaTime;
    }
}
