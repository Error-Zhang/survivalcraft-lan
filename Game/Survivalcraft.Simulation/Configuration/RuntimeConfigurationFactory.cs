#nullable enable

namespace Survivalcraft.Simulation.Configuration;

/// <summary>
/// 由外部配置源提供的运行时覆盖项。
/// </summary>
public sealed record RuntimeConfigurationOverrides {
    public int? VisibilityRange { get; init; }

    public float? CreativeReach { get; init; }

    public float? CreativeDigTime { get; init; }

    public float? LowFpsToTimeDeceleration { get; init; }

    public bool? UseApiSleepTimeAcceleration { get; init; }

    public bool? MultithreadedTerrainUpdate { get; init; }

    public int? ServerPort { get; init; }

    public int? NetworkChunkSize { get; init; }

    public bool? AllowLanConnection { get; init; }

    public string? CenterServerUrl { get; init; }
}

/// <summary>
/// 将配置源的覆盖项合并为经过校验的运行时快照。
/// </summary>
public static class RuntimeConfigurationSnapshotFactory {
    public static RuntimeConfigurationSnapshot Create(RuntimeConfigurationOverrides? overrides = null) {
        overrides ??= new RuntimeConfigurationOverrides();
        SimulationSettings simulationDefaults = SimulationSettingsDefaults.Create();
        ServerRuntimeOptions serverDefaults = ServerRuntimeOptionsDefaults.Create();

        SimulationSettings simulation = new() {
            VisibilityRange = overrides.VisibilityRange ?? simulationDefaults.VisibilityRange,
            CreativeReach = overrides.CreativeReach ?? simulationDefaults.CreativeReach,
            CreativeDigTime = overrides.CreativeDigTime ?? simulationDefaults.CreativeDigTime,
            LowFpsToTimeDeceleration = overrides.LowFpsToTimeDeceleration
                ?? simulationDefaults.LowFpsToTimeDeceleration,
            UseApiSleepTimeAcceleration = overrides.UseApiSleepTimeAcceleration
                ?? simulationDefaults.UseApiSleepTimeAcceleration,
            MultithreadedTerrainUpdate = overrides.MultithreadedTerrainUpdate
                ?? simulationDefaults.MultithreadedTerrainUpdate
        };

        ServerRuntimeOptions server = new() {
            ServerPort = overrides.ServerPort ?? serverDefaults.ServerPort,
            NetworkChunkSize = overrides.NetworkChunkSize ?? serverDefaults.NetworkChunkSize,
            AllowLanConnection = overrides.AllowLanConnection ?? serverDefaults.AllowLanConnection,
            CenterServerUrl = string.IsNullOrWhiteSpace(overrides.CenterServerUrl)
                ? serverDefaults.CenterServerUrl
                : overrides.CenterServerUrl
        };

        RuntimeConfigurationSnapshot snapshot = new(simulation, server);
        snapshot.Validate();
        return snapshot;
    }
}
