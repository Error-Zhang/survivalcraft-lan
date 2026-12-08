using System.Net;
using Engine;
using Game.Network;
using Survivalcraft.Multiplayer;

namespace Game;

public sealed class DedicatedServerSession : IDisposable {
    readonly NetworkServer m_server;
    bool m_disposed;
    double m_nextSaveTime = Time.RealTime + 60;

    public int Port => m_server.Port;

    DedicatedServerSession(NetworkServer server) => m_server = server;

    public static DedicatedServerSession Start(string worldName, IPAddress listenAddress, int port) {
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
                string.Equals(info.WorldSettings.Name, worldName, StringComparison.Ordinal));
            world ??= WorldsManager.CreateWorld(new WorldSettings { Name = worldName });
            GameManager.LoadProject(world, gamesWidget: null);

            NetworkManager.NetworkServer = server;
            return new DedicatedServerSession(server);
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
        GameManager.UpdateProject(dt);
        if (Time.RealTime >= m_nextSaveTime) {
            GameManager.SaveProject(waitForCompletion: false, showErrorDialog: false, TerrainSavePurpose.Autosave);
            m_nextSaveTime = Time.RealTime + 60;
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
                GameManager.SaveProject(waitForCompletion: true, showErrorDialog: false);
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

internal static class DedicatedServerBootstrap {
    public static void Initialize() {
        SurvivalCraftModEntity builtIn = InitializePlatformAndContent();
        InitializeRuntimeServices(builtIn);
        InitializeAssetCatalogs();
        InitializeWorldServices();
    }

    static SurvivalCraftModEntity InitializePlatformAndContent() {
        SettingsManager.Initialize(headless: true);
        SettingsManager.CommunityPlayedTimeReportingEnabled = false;
        ContentManager.Initialize();
        ModsManager.Initialize(discoverDynamicMods: false);
        SurvivalCraftModEntity builtIn = ModsManager.SurvivalCraftModEntity;
        ModsManager.ModList.Add(builtIn);
        ModsManager.PackageNameToModEntity.Add(builtIn.modInfo.PackageName, builtIn);
        builtIn.CombineContent();
        ModsManager.RegisterModAssembly(typeof(DedicatedServerSession).Assembly);
        builtIn.HandleAssembly(typeof(DedicatedServerSession).Assembly);
        new NetworkGameplayHooks().Register();
        MultiplayerModIntegration modIntegration = new();
        modIntegration.Register();
        modIntegration.PrepareModAssemblies([]);
        CompatNetCore.InitializeNetwork();

        LanguageControl.RegisterBuiltInLanguages();
        LanguageControl.Initialize("en-US");
        builtIn.LoadLauguage();
        LanguageControl.SetUsual();
        ModsManager.DealWithTempModHooks();
        return builtIn;
    }

    static void InitializeRuntimeServices(SurvivalCraftModEntity builtIn) {
        ClothingSlot.Initialize();
        DatabaseManager.Load(builtIn.LoadDatabase());
    }

    static void InitializeAssetCatalogs() {
        Animation.AnimationDriverRegistration.Register();
        Animation.AnimationResources.Load();
        BlockAssetCatalog.Initialize();
    }

    static void InitializeWorldServices() {
        BlockRegistry.Initialize();
        CraftingRecipesManager.Initialize();
        CharacterSkinsManager.Initialize();
        LightingManager.Initialize();
        WorldsManager.Initialize();
    }
}
