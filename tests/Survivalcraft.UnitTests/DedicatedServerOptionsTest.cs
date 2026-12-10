using System.Net;
using Survivalcraft.Authoritative.Contracts;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class DedicatedServerOptionsTest {
    [Fact]
    public void ParseAppliesDeploymentArguments() {
        DedicatedServerOptions options = DedicatedServerOptions.Parse([
            "--world", "RemoteWorld",
            "--data-dir", "data/server",
            "--listen-address", "192.0.2.15",
            "--port", "28900",
            "--autosave-interval", "12.5"
        ]);

        Assert.Equal("RemoteWorld", options.World);
        Assert.Equal(Path.GetFullPath("data/server"), options.DataDirectory);
        Assert.Equal(IPAddress.Parse("192.0.2.15"), options.ListenAddress);
        Assert.Equal(28900, options.Port);
        Assert.Equal(TimeSpan.FromSeconds(12.5), options.AutosaveInterval);
    }

    [Theory]
    [InlineData("--port", "-1")]
    [InlineData("--port", "65536")]
    [InlineData("--listen-address", "::1")]
    [InlineData("--autosave-interval", "0")]
    [InlineData("--autosave-interval", "NaN")]
    public void ParseRejectsInvalidDeploymentArguments(string option, string value) {
        Assert.Throws<ArgumentException>(() => DedicatedServerOptions.Parse([option, value]));
    }
}
