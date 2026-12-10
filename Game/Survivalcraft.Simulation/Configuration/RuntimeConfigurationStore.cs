namespace Survivalcraft.Simulation.Configuration;

/// <summary>
/// 以原子引用替换运行时配置，读路径不需要锁，也不会看到半更新状态。
/// </summary>
public sealed class RuntimeConfigurationStore {
    RuntimeConfigurationSnapshot m_current;

    public RuntimeConfigurationStore(RuntimeConfigurationSnapshot initial) {
        ArgumentNullException.ThrowIfNull(initial);
        initial.Validate();
        m_current = initial;
    }

    public RuntimeConfigurationSnapshot Current => Volatile.Read(ref m_current);

    public void Replace(RuntimeConfigurationSnapshot next) {
        ArgumentNullException.ThrowIfNull(next);
        next.Validate();
        Volatile.Write(ref m_current, next);
    }
}
