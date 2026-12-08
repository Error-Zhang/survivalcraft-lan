using Engine.Media;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModelFormatRegistryTest {
    [Fact]
    public void RejectsAnUnregisteredFormat() {
        ModelFileFormat format = (ModelFileFormat)int.MaxValue;
        using MemoryStream stream = new([1, 2, 3]);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => ModelFormatRegistry.Load(stream, format));

        Assert.Contains("尚未注册加载器", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GltfCallbackRemainsAvailableThroughTheRegistryFacade() {
        Func<string, Stream> prior = ModelFormatRegistry.ExternalStreamResolver;
        Func<string, Stream> callback = _ => new MemoryStream();
        try {
            ModelFormatRegistry.ExternalStreamResolver = callback;
            Assert.Same(callback, GltfLoader.LoadExternalStreamCallback);
        }
        finally {
            ModelFormatRegistry.ExternalStreamResolver = prior;
        }
    }
}
