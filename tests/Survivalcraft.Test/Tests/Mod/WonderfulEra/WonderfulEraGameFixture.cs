using System;
using System.IO;

namespace Survivalcraft.Test;

// 两个游戏进程都加载 WonderfulEra 模组，使用游戏内置的联机适配。
public sealed class WonderfulEraGameFixture : GameFixture {
    private const string ModPathEnvironmentVariable = "SURVIVALCRAFT_WONDERFULERA_MOD_PATH";
    private const string DefaultModFileName = "wonderfulera_v1.9.3a.scmod";

    protected override void ConfigureContext(GameContext context) {
        context.InstallMod(FindModPackage());
    }

    private static string FindModPackage() {
        string? configuredPath = Environment.GetEnvironmentVariable(ModPathEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(configuredPath)) {
            return configuredPath;
        }

        return Path.Combine(
            @"C:\Users\tk34\Desktop\N\pulled_mods",
            DefaultModFileName);
    }

}
