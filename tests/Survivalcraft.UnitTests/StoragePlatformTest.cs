using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class StoragePlatformTest : IDisposable {
    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-platform-storage-");

    [Fact]
    public void FileOperationsUseTheSameResolvedSystemPath() {
        string parent = "system:" + m_directory.FullName.Replace('\\', '/');
        string file = Storage.CombinePaths(parent, "文件.bin");
        Storage.WriteAllBytes(file, [1, 2, 3]);
        Storage.CreateDirectory(Storage.CombinePaths(parent, "sub"));

        Assert.True(Storage.FileExists(file));
        Assert.True(Storage.TryGetFileSize(file, out long size));
        Assert.Equal(3, size);
        Assert.Equal(new byte[] { 1, 2, 3 }, Storage.ReadAllBytes(file));
        Assert.Equal("文件.bin", Assert.Single(Storage.ListFileNames(parent)));
        Assert.Equal("sub", Assert.Single(Storage.ListDirectoryNames(parent)));
        Assert.Equal(Path.Combine(m_directory.FullName, "文件.bin"), Storage.GetSystemPath(file));
        Assert.False(Storage.TryGetFileSize(Storage.CombinePaths(parent, "missing"), out _));
    }

    [Fact]
    public async Task FilePickerRejectsCreateModeBeforeCallingPlatform() {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Storage.ChooseFile(mode: OpenFileMode.Create));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SamePathMoveKeepsTheOriginalFile(bool safely) {
        string path = Path.Combine(m_directory.FullName, "world.dat");
        File.WriteAllText(path, "original");

        MoveFile(safely)(path, Path.Combine(m_directory.FullName, ".", "world.dat"));

        Assert.Equal("original", File.ReadAllText(path));
        Assert.Single(m_directory.EnumerateFiles());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingSourceKeepsTheExistingDestination(bool safely) {
        string destination = Path.Combine(m_directory.FullName, "world.dat");
        File.WriteAllText(destination, "original");

        Assert.Throws<FileNotFoundException>(() =>
            MoveFile(safely)(Path.Combine(m_directory.FullName, "missing.tmp"), destination));

        Assert.Equal("original", File.ReadAllText(destination));
        Assert.Single(m_directory.EnumerateFiles());
    }

    [Fact]
    public void MoveBetweenDirectoriesOverwritesAndRemovesItsStagingFiles() {
        DirectoryInfo sourceDirectory = m_directory.CreateSubdirectory("source");
        string source = Path.Combine(sourceDirectory.FullName, "world.tmp");
        string destination = Path.Combine(m_directory.FullName, "world.dat");
        File.WriteAllText(source, "replacement");
        File.WriteAllText(destination, "original");

        Storage.MoveFile(source, destination);

        Assert.Equal("replacement", File.ReadAllText(destination));
        Assert.Empty(sourceDirectory.EnumerateFiles());
        Assert.Single(m_directory.EnumerateFiles());
    }

    [Fact]
    public void MoveBetweenDirectoriesRestoresSourceWhenTheDestinationIsLocked() {
        DirectoryInfo sourceDirectory = m_directory.CreateSubdirectory("source");
        string source = Path.Combine(sourceDirectory.FullName, "world.tmp");
        string destination = Path.Combine(m_directory.FullName, "world.dat");
        File.WriteAllText(source, "replacement");
        File.WriteAllText(destination, "original");

        using (File.Open(destination, FileMode.Open, FileAccess.Read, FileShare.Read)) {
            Exception error = Record.Exception(() => Storage.MoveFileSafely(source, destination));
            Assert.True(error is IOException or UnauthorizedAccessException, error?.ToString());
        }

        Assert.Equal("replacement", File.ReadAllText(source));
        Assert.Equal("original", File.ReadAllText(destination));
        Assert.Single(sourceDirectory.EnumerateFiles());
        Assert.Single(m_directory.EnumerateFiles());
    }

    static Action<string, string> MoveFile(bool safely) => safely ? Storage.MoveFileSafely : Storage.MoveFile;

    public void Dispose() => m_directory.Delete(recursive: true);
}
