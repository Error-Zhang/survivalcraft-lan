using Engine;
using Survivalcraft.Multiplayer;

namespace Game;

internal static class DedicatedServerBootstrap {
    public static void Initialize() {
        SurvivalCraftModEntity builtIn = InitializePlatformAndContent();
        InitializeRuntimeServices(builtIn);
        InitializeWorldServices();
    }

    static SurvivalCraftModEntity InitializePlatformAndContent() {
        SettingsManager.InitializeSimulationDefaults();
        GameRuntimeServices.ConfigureApplicationFromSettings();
        SettingsManager.CommunityPlayedTimeReportingEnabled = false;
        ContentManager.Initialize();
        ModsManager.Initialize(discoverDynamicMods: false);
        SurvivalCraftModEntity builtIn = ModsManager.SurvivalCraftModEntity;
        ModsManager.AddActiveMod(builtIn);
        ModsManager.RegisterModEntity(builtIn.modInfo.PackageName, builtIn);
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

    static void InitializeWorldServices() {
        BlockRegistry.Initialize();
        CraftingRecipesManager.Initialize();
        CharacterSkinsManager.Initialize();
        LightingManager.Initialize();
        WorldsManager.Initialize();
    }
}
