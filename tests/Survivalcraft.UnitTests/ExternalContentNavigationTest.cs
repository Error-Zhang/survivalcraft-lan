#nullable enable

using System.Runtime.CompilerServices;
using Game;
using SC4Android;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ExternalContentNavigationTest {
    [Fact]
    public void SwitchingToDropboxResetsToItsApiRoot() {
        string root = Path.GetPathRoot(AppContext.BaseDirectory)!;
        string localDirectory = Path.Combine(root, "scdev", "local");
        IExternalContentProvider disk = (DiskExternalContentProvider)RuntimeHelpers.GetUninitializedObject(typeof(DiskExternalContentProvider));
        IExternalContentProvider dropbox = new DropboxExternalContentProvider();
        ExternalContentScreen screen = (ExternalContentScreen)RuntimeHelpers.GetUninitializedObject(typeof(ExternalContentScreen));
        screen.m_externalContentProvider = disk;
        screen.SetPath(localDirectory);
        Assert.Equal(localDirectory, screen.m_path);

        screen.m_externalContentProvider = dropbox;
        screen.SetPath(null);

        Assert.Equal("/", screen.m_path);
        Assert.Equal(string.Empty, DropboxExternalContentProvider.NormalizePath(screen.m_path));
        Assert.Null(dropbox.GetParentDirectory(screen.m_path));
    }

    [Theory]
    [InlineData("/A/", "/A", "/")]
    [InlineData("A/B", "/A/B", "/A")]
    [InlineData("/", "/", null)]
    public void DropboxNavigatesWithinItsSlashSeparatedDirectoryTree(string input, string directory, string? parent) {
        IExternalContentProvider dropbox = new DropboxExternalContentProvider();

        Assert.Equal(directory, dropbox.GetDirectoryPath(input));
        Assert.Equal(parent, dropbox.GetParentDirectory(input));
    }

    [Fact]
    public void DiskNavigationStopsAtTheNativeFilesystemRoot() {
        string root = Path.GetPathRoot(AppContext.BaseDirectory)!;
        string child = Path.Combine(root, "child");
        IExternalContentProvider disk = (DiskExternalContentProvider)RuntimeHelpers.GetUninitializedObject(typeof(DiskExternalContentProvider));

        Assert.Equal(child, disk.GetDirectoryPath(child + Path.DirectorySeparatorChar));
        Assert.Equal(root, disk.GetParentDirectory(child));
        Assert.Null(disk.GetParentDirectory(root));
    }

    [Fact]
    public void AndroidNavigationCannotClimbAboveItsMountedStorageRoot() {
        string root = Path.Combine(Path.GetPathRoot(AppContext.BaseDirectory)!, "storage", "emulated", "0");
        string child = Path.Combine(root, "Downloads");
        string outside = Path.Combine(Path.GetDirectoryName(root)!, "01", "other");

        Assert.Equal(root, AndroidSdCardExternalContentProvider.GetParentWithinRoot(child, root));
        Assert.Null(AndroidSdCardExternalContentProvider.GetParentWithinRoot(root + Path.DirectorySeparatorChar, root));
        Assert.Null(AndroidSdCardExternalContentProvider.GetParentWithinRoot(outside, root));
        Assert.Null(AndroidSdCardExternalContentProvider.GetParentWithinRoot(Path.Combine(root, "..", "01"), root));
    }
}
