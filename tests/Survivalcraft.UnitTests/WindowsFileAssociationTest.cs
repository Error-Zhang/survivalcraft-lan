using Engine.Platform;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class WindowsFileAssociationTest {
    const string DotNetPath = @"C:\Program Files\dotnet\dotnet.exe";
    const string ProgIdPrefix = "SurvivalcraftTest";
    const string ApplicationName = "Survivalcraft";
    const string ModCommandPath = @"Software\Classes\SurvivalcraftTest.scmod\shell\open\command";
    static readonly FileAssociationType[] m_types = [new(".scmod", "Mod package", "模组包")];

    [Fact]
    public void BatchAndAppHostShareTheSameAssociation() {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("SC install ");
        string assembly = Path.Join(directory.FullName, "Survivalcraft.dll");
        string appHost = Path.ChangeExtension(assembly, ".exe");
        try {
            File.WriteAllBytes(appHost, []);
            var batchLaunch = WindowsFileAssociations.ResolveApplicationLaunch(DotNetPath, assembly);
            var appHostLaunch = WindowsFileAssociations.ResolveApplicationLaunch(appHost, null);

            Assert.Equal(appHostLaunch, batchLaunch);
            Assert.Equal(appHost, batchLaunch.IconPath);
            Assert.Equal($"\"{appHost}\" \"%1\"", batchLaunch.Command);
        }
        finally {
            File.Delete(appHost);
            directory.Delete();
        }
    }

    [Fact]
    public void PortableDllAssociationReplacesTheOldDotNetCommand() {
        string assembly = Path.Join(Path.GetTempPath(), $"{Guid.NewGuid():N} SC install", "Survivalcraft.dll");
        var launch = WindowsFileAssociations.ResolveApplicationLaunch(DotNetPath, assembly);
        var oldLaunch = new WindowsFileAssociations.ApplicationLaunch($"\"{DotNetPath}\" \"%1\"", DotNetPath);
        MemoryRegistry registry = new();

        WindowsFileAssociations.Register(registry, oldLaunch, ProgIdPrefix, ApplicationName, m_types);
        Assert.False(WindowsFileAssociations.IsRegistered(registry, launch, ProgIdPrefix, ApplicationName, [".scmod"]));

        WindowsFileAssociations.Register(registry, launch, ProgIdPrefix, ApplicationName, m_types);

        Assert.True(WindowsFileAssociations.IsRegistered(registry, launch, ProgIdPrefix, ApplicationName, [".scmod"]));
        Assert.Equal($"\"{DotNetPath}\" \"{assembly}\" \"%1\"", registry.Open(ModCommandPath).GetString(string.Empty));
        Assert.Equal(assembly, launch.IconPath);
    }

    sealed class MemoryRegistry : WindowsFileAssociations.IRegistry {
        readonly Dictionary<string, MemoryKey> m_keys = new(StringComparer.OrdinalIgnoreCase);

        public WindowsFileAssociations.IRegistryKey Create(string path) {
            if (!m_keys.TryGetValue(path, out MemoryKey key)) {
                key = new MemoryKey();
                m_keys.Add(path, key);
            }
            return key;
        }

        public WindowsFileAssociations.IRegistryKey Open(string path, bool writable = false) =>
            m_keys.GetValueOrDefault(path);

        public void DeleteTree(string path) => throw new NotSupportedException();

        sealed class MemoryKey : WindowsFileAssociations.IRegistryKey {
            readonly Dictionary<string, string> m_values = new(StringComparer.OrdinalIgnoreCase);

            public void SetString(string name, string value) => m_values[name] = value;
            public void SetEmptyValue(string name) => m_values[name] = string.Empty;
            public string GetString(string name) => m_values.GetValueOrDefault(name);
            public bool HasValue(string name) => m_values.ContainsKey(name);
            public void DeleteValue(string name) => m_values.Remove(name);
            public void Dispose() { }
        }
    }
}
