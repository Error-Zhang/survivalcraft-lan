using Engine.Graphics;
using Engine.Media;
using Game;
using Game.IContentReader;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class ContentDecodedCacheTest {
    static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public void CacheUsesRequestedTypeAndReusesAValidDerivedResultAcrossSingleInputAliases() {
        using ContentTestAssets assets = new();
        string name = NewAssetName();
        int decodes = 0;
        assets.AddReader(new Reader<Asset>(["res"], _ => {
            decodes++;
            return new DerivedAsset("base");
        }));
        assets.AddReader(new Reader<DerivedAsset>(["res"], _ => new DerivedAsset("derived")));
        assets.Add(name + ".res", "");

        Asset byDefault = ContentManager.Get<Asset>(name);
        Assert.IsType<DerivedAsset>(byDefault);
        Assert.Same(byDefault, ContentManager.Get<Asset>(name, "res"));
        Assert.Same(byDefault, ContentManager.Get<Asset>(name, ".res"));
        Assert.Equal(1, decodes);
        Assert.NotSame(byDefault, ContentManager.Get<DerivedAsset>(name));

        ContentManager.Dispose(name + ".res");
        Assert.Equal(1, byDefault.DisposeCount);
        Assert.False(ContentManager.IsContent(byDefault));
        Assert.NotSame(byDefault, ContentManager.Get<Asset>(name));
    }

    [Fact]
    public void DefaultMultiInputReadersKeepTheirOwnOrderedCacheEntry() {
        using ContentTestAssets assets = new();
        string name = NewAssetName();
        assets.AddReader(new Reader<Asset>(["first", "second"], contents =>
            new Asset(string.Join(",", contents.Select(content => content.ContentSuffix)))));
        assets.Add(name + ".second", "");

        Asset one = ContentManager.Get<Asset>(name);
        Assert.Same(one, ContentManager.Get<Asset>(name, "second"));
        assets.Add(name + ".first", "");
        Assert.Equal(0, one.DisposeCount);
        Assert.Same(one, ContentManager.Get<Asset>(name, "second"));

        Asset both = ContentManager.Get<Asset>(name);
        Assert.Equal(".first,.second", both.Content);
        Assert.Same(both, ContentManager.Get<Asset>(name));
        Assert.Equal(".first", ContentManager.Get<Asset>(name, "first").Content);
    }

    [Fact]
    public void GenericStreamRequestsAlwaysOpenIndependentViews() {
        using ContentTestAssets assets = new();
        string name = NewAssetName();
        assets.Add(name + ".txt", "abc");

        using Stream first = ContentManager.Get<Stream>(name + ".txt");
        using Stream second = ContentManager.Get<Stream>(name, "txt");
        Assert.Equal('a', first.ReadByte());
        Assert.Equal('b', first.ReadByte());
        first.Dispose();
        Assert.Equal('a', second.ReadByte());
        Assert.False(second.CanWrite);
        Assert.False(ContentManager.IsContent(second));
        Assert.Null(ContentManager.Get<Stream>(name, "missing", false));
    }

    [Fact]
    public async Task ResourceReplacementDoesNotExposeAnEmptyRegistryToReaders() {
        using ContentTestAssets assets = new();
        string name = NewAssetName();
        assets.AddReader(new Reader<Asset>(["txt"], contents => new Asset(contents[0].ContentPath)));
        assets.Add(name + ".txt", "old");
        Assert.Equal(name, ContentManager.Get<Asset>(name).Content);

        using ManualResetEventSlim added = new();
        using ManualResetEventSlim release = new();
        Task replacement = Task.Run(() => ContentManager.ReplaceResources(() => {
            assets.Add(name + ".txt", "new");
            added.Set();
            Assert.True(release.Wait(s_timeout));
        }));
        Assert.True(added.Wait(s_timeout));
        Task<Asset> read = Task.Run(() => ContentManager.Get<Asset>(name));
        Assert.False(read.Wait(TimeSpan.FromMilliseconds(50)));
        release.Set();

        await replacement.WaitAsync(s_timeout);
        Assert.Equal(name, (await read.WaitAsync(s_timeout)).Content);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SlowDecodePublishesTheCurrentValueAndReleasesItsUnusedResult(bool replaceInput) {
        using ContentTestAssets assets = new();
        string name = NewAssetName();
        using ManualResetEventSlim firstReading = new();
        using ManualResetEventSlim continueFirst = new();
        Asset firstValue = null;
        int reads = 0;
        assets.AddReader(new Reader<Asset>(["res"], contents => {
            using StreamReader stream = new(contents[0].OpenRead());
            Asset value = new(stream.ReadToEnd());
            if (Interlocked.Increment(ref reads) == 1) {
                firstValue = value;
                firstReading.Set();
                Assert.True(continueFirst.Wait(s_timeout));
            }
            return value;
        }));
        assets.Add(name + ".res", "first");

        Task<Asset> pending = Task.Run(() => ContentManager.Get<Asset>(name));
        Asset winner;
        try {
            Assert.True(firstReading.Wait(s_timeout));
            if (replaceInput) {
                assets.Add(name + ".res", "new");
            }
            winner = await Task.Run(() => ContentManager.Get<Asset>(name, "res")).WaitAsync(s_timeout);
        }
        finally {
            continueFirst.Set();
        }

        Assert.Same(winner, await pending.WaitAsync(s_timeout));
        Assert.Equal(replaceInput ? "new" : "first", winner.Content);
        Assert.Equal(1, firstValue.DisposeCount);
        Assert.Equal(0, winner.DisposeCount);
        Assert.Equal(2, reads);
    }

    [Fact]
    public void EvictingBitmapFontLeavesTheCachedTextureAvailable() {
        using ContentTestAssets assets = new();
        string name = NewAssetName();
        ProbeTexture image = new();
        assets.AddReader(new Reader<Texture2D>(["png"], _ => image));
        assets.AddReader(new BitmapFontReader());
        assets.Add(name + ".lst", "1\n? 0 0 1 1 0 0 1\n8\n0 0\n1\n?\n");
        assets.Add(name + ".png", "");

        BitmapFont font = ContentManager.Get<BitmapFont>(name);
        Assert.Same(image, font.Texture);
        ContentManager.Dispose(name);

        Assert.Null(font.Texture);
        Assert.Equal(0, image.DisposeCount);
        Assert.Same(image, ContentManager.Get<Texture2D>(name, "png"));
        Assert.Same(image, ContentManager.Get<BitmapFont>(name).Texture);
    }

    static string NewAssetName() => $"Tests/ContentCache/{Guid.NewGuid():N}";

    sealed class Reader<T>(string[] suffixes, Func<ContentInfo[], T> read) : IContentReader {
        public override string Type => typeof(T).FullName;
        public override string[] DefaultSuffix => suffixes;
        public override object Get(ContentInfo[] contents) => read(contents);
    }

    class Asset(string content) : IDisposable {
        public string Content { get; } = content;
        public int DisposeCount { get; private set; }
        public void Dispose() => DisposeCount++;
    }

    sealed class DerivedAsset(string content) : Asset(content);

    sealed class ProbeTexture : Texture2D {
        public int DisposeCount { get; private set; }
        public override void Dispose() => DisposeCount++;
    }
}
