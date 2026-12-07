using Engine;
using Game.Network;
using GameEntitySystem;

namespace Game;

internal sealed class MultiplayerModIntegration : ModLoader {
    private static readonly GhoulCompatNetAdapter s_ghoulAdapter = new();
    private static readonly SiyahAkrepCompatNetAdapter s_siyahAkrepAdapter = new();
    private static readonly object s_preloadSync = new();

    private static readonly ICompatNetAdapter[] s_builtinAdapters = CreateBuiltInAdapters();

    private static IReadOnlyList<ICompatNetAdapter> BuiltInAdapters => s_builtinAdapters;

    private static ICompatNetAdapter[] CreateBuiltInAdapters() {
        List<ICompatNetAdapter> adapters = [
            s_ghoulAdapter,
            s_siyahAkrepAdapter
        ];
        return adapters.ToArray();
    }

    internal void Register() {
        ModsManager.RegisterHook("OnIUpdateableUpdate", this);
        ModsManager.RegisterHook("SubsystemUpdate", this);
        ModsManager.RegisterHook("OnShowDialog", this);
        foreach (ICompatNetAdapter adapter in BuiltInAdapters) {
            CompatNetAdapterRegistry.Register(adapter);
        }
    }

    public override void OnShowDialog(ref ContainerWidget parentWidget, ref Dialog dialog) {
        NeorxnaCompatRuntime.FixRecipeDialogParent(ref parentWidget, dialog);
    }

    internal void PrepareModAssemblies(IList<ModAssemblyImage> assemblies) {
        lock (s_preloadSync) {
            // 预加载模组已创建，将它们提供的适配器与内置适配器一起注册。
            CompatNetCore.Reset();
            CompatNetAdapterRegistry.Reset();
            foreach (ICompatNetAdapter adapter in BuiltInAdapters) {
                CompatNetAdapterRegistry.Register(adapter);
            }
            foreach (ICompatNetAdapter adapter in ModsManager.ModLoaders.OfType<ICompatNetAdapter>()) {
                CompatNetAdapterRegistry.Register(adapter);
            }

            foreach (ICompatNetAdapter adapter in CompatNetAdapterRegistry.Adapters) {
                adapter.OnPreloadAssemblies(assemblies);
            }

        }
    }

    public override void OnIUpdateableUpdate(
        SubsystemUpdate subsystemUpdate,
        IUpdateable updateable,
        float dt,
        out bool skip) {
        skip = false;
        if (NetworkManager.IsServerRunning) {
            foreach (ICompatNetAdapter adapter in CompatNetAdapterRegistry.Adapters) {
                if (adapter.ShouldSkipServerUpdate(updateable)) {
                    skip = true;
                    return;
                }
            }
            return;
        }
        if (!NetworkManager.IsClientRunning) {
            return;
        }

        foreach (ICompatNetAdapter adapter in CompatNetAdapterRegistry.Adapters) {
            if (adapter.ShouldSkipClientUpdate(updateable)) {
                skip = true;
                return;
            }
        }
    }

    public override void SubsystemUpdate(SubsystemUpdate subsystemUpdate, float dt) {
        if (!NetworkManager.IsServerRunning) {
            return;
        }

        foreach (ICompatNetAdapter adapter in CompatNetAdapterRegistry.Adapters) {
            try {
                adapter.OnServerUpdate(dt);
            }
            catch (Exception e) {
                Log.Error(
                    $"[Survivalcraft.CompatNet] Server state update failed for {adapter.AdapterName}: {e}");
            }
        }
    }
}
