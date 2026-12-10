namespace Survivalcraft.Simulation.Configuration;

/// <summary>
/// 世界模拟使用的配置快照。
/// </summary>
public sealed record SimulationSettings {
    public int VisibilityRange { get; init; } = 128;

    public float CreativeReach { get; init; } = 7.5f;

    public float CreativeDigTime { get; init; } = 0.33f;

    public float LowFpsToTimeDeceleration { get; init; } = 10f;

    public bool UseApiSleepTimeAcceleration { get; init; }

    public bool MultithreadedTerrainUpdate { get; init; } = true;

    public void Validate() {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(VisibilityRange);
        ValidateFinitePositive(CreativeReach, nameof(CreativeReach));
        ValidateFinitePositive(CreativeDigTime, nameof(CreativeDigTime));
        ValidateFinitePositive(LowFpsToTimeDeceleration, nameof(LowFpsToTimeDeceleration));
    }

    static void ValidateFinitePositive(float value, string name) {
        if (!float.IsFinite(value) || value <= 0f) {
            throw new ArgumentOutOfRangeException(name);
        }
    }
}

public static class SimulationSettingsDefaults {
    public static SimulationSettings Create() {
        SimulationSettings settings = new();
        settings.Validate();
        return settings;
    }
}
