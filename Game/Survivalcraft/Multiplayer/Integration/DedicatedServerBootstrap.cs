using Engine;
using Survivalcraft.Multiplayer;

namespace Game;

internal static class DedicatedServerBootstrap {
    public static void Initialize() {
        SurvivalCraftModEntity builtIn = InitializePlatformAndContent();
        InitializeRuntimeServices(builtIn);
        InitializeAssetCatalogs();
        InitializeWorldServices();
    }

    static SurvivalCraftModEntity InitializePlatformAndContent() {
        SettingsManager.InitializeSimulationDefaults();
        GameRuntimeServices.ConfigureApplicationFromSettings();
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
        // 专用服务器不创建实体模型，跳过动画模板和动画配置解析，避免加载客户端表现资源。
        if (!GameRuntimeServices.IsHeadless) {
            Animation.AnimationDriverRegistration.Register();
            Animation.AnimationResources.Load();
        }
        if (!GameRuntimeServices.IsHeadless) {
            BlockAssetCatalog.Initialize();
        }
    }

    static void InitializeWorldServices() {
        BlockRegistry.Initialize();
        CraftingRecipesManager.Initialize();
        CharacterSkinsManager.Initialize();
        LightingManager.Initialize();
        WorldsManager.Initialize();
    }
}
