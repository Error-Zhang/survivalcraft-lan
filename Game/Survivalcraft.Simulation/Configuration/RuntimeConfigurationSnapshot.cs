namespace Survivalcraft.Simulation.Configuration;

/// <summary>
/// 进程级运行时配置快照，保证模拟和服务器参数以同一版本发布。
/// </summary>
public sealed record RuntimeConfigurationSnapshot(
    SimulationSettings Simulation,
    ServerRuntimeOptions Server) {
    public void Validate() {
        ArgumentNullException.ThrowIfNull(Simulation);
        ArgumentNullException.ThrowIfNull(Server);
        Simulation.Validate();
        Server.Validate();
    }
}

public static class RuntimeConfigurationSnapshotDefaults {
    public static RuntimeConfigurationSnapshot Create() {
        RuntimeConfigurationSnapshot snapshot = new(
            SimulationSettingsDefaults.Create(),
            ServerRuntimeOptionsDefaults.Create());
        snapshot.Validate();
        return snapshot;
    }
}
