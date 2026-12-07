using System.Collections;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("Engine dispatcher")]
public sealed class WorldListRefreshTest {
    static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public void WorldListRefreshPublishesAStableSnapshot() {
        using Fixture fixture = new();
        fixture.CreateWorld("World");
        WorldsManager.UpdateWorldsList();
        ReadOnlyList<WorldInfo> first = WorldsManager.WorldInfos;
        fixture.CreateWorld("Second");

        WorldsManager.UpdateWorldsList();

        Assert.Equal("World", Storage.GetFileName(Assert.Single(first).DirectoryName));
        Assert.Equal(2, WorldsManager.WorldInfos.Count);
    }

    [Fact]
    public void WorldSummaryIncludesDeepRegionsAndSnapshotsEvenWithDamagedProjectXml() {
        using Fixture fixture = new();
        string world = fixture.CreateWorld("World");
        string regionDirectory = Directory.CreateDirectory(Path.Combine(world, "Regions3D", "bands", "2", "files")).FullName;
        string snapshotDirectory = Directory.CreateDirectory(Path.Combine(world, "backups", "archive")).FullName;
        string project = Path.Combine(world, "Project.xml");
        string region = Path.Combine(regionDirectory, "Region -1,3,2.dat");
        string snapshot = Path.Combine(snapshotDirectory, "previous.snapshot");
        string empty = Path.Combine(snapshotDirectory, ".latest.snapshot");
        File.WriteAllText(project, "<Project");
        File.WriteAllBytes(region, new byte[4096]);
        File.WriteAllBytes(snapshot, new byte[128]);
        File.WriteAllBytes(empty, []);
        DateTime newest = DateTime.UtcNow.AddHours(2);
        File.SetLastWriteTimeUtc(empty, newest);
        if (OperatingSystem.IsWindows()) {
            File.SetAttributes(empty, File.GetAttributes(empty) | FileAttributes.Hidden);
        }

        string logicalWorld = "system:" + world.Replace('\\', '/');
        WorldInfo info = WorldsManager.GetWorldInfo(logicalWorld);

        Assert.NotNull(info);
        Assert.Equal(logicalWorld, info.DirectoryName);
        Assert.Equal(4096 + 128 + new FileInfo(project).Length + new FileInfo(Path.Combine(world, "region.dat")).Length, info.Size);
        Assert.Equal(File.GetLastWriteTimeUtc(empty), info.LastSaveTime);
        Assert.Equal(string.Empty, info.SerializationVersion);
    }

    [Fact]
    public void EnterKeepsTheCapturedSelectionAndDiscardsTheResultWhenNavigatingAway() {
        using Fixture fixture = new();
        fixture.CreateWorld("World");
        fixture.CreateWorld("Other");
        using PlayScreen screen = new();
        ScreensManager.CurrentScreen = screen;
        WorldsManager.UpdateWorldsList();
        screen.m_worldsListWidget.AddItems(WorldsManager.WorldInfos);
        WorldInfo selected = WorldsManager.WorldInfos.Find(world => Storage.GetFileName(world.DirectoryName) == "World");
        screen.m_worldsListWidget.SelectedItem = selected;

        screen.Enter([]);
        screen.m_worldsListWidget.SelectedItem = null;
        PumpNextCompletion();

        WorldInfo committed = Assert.IsType<WorldInfo>(screen.m_worldsListWidget.SelectedItem);
        Assert.Equal(selected.DirectoryName, committed.DirectoryName);
        Assert.NotSame(selected, committed);

        fixture.CreateWorld("Third");
        screen.Enter(["Third"]);
        Screen nextScreen = new();
        ScreensManager.CurrentScreen = nextScreen;
        PumpNextCompletion();

        Assert.Same(nextScreen, ScreensManager.CurrentScreen);
        Assert.Same(committed, screen.m_worldsListWidget.SelectedItem);
        Assert.Equal(2, WorldsManager.WorldInfos.Count);
        Assert.Equal(2, screen.m_worldsListWidget.Items.Count);
    }

    [Fact]
    public void ReenteringBeforeDispatchKeepsOnlyTheNewRequest() {
        using Fixture fixture = new();
        fixture.CreateWorld("World");
        using PlayScreen screen = new();
        ScreensManager.CurrentScreen = screen;

        screen.Enter(["World"]);
        Assert.True(SpinWait.SpinUntil(() => PendingDispatchCount() == 1, s_timeout));
        fixture.CreateWorld("Second");
        screen.Enter([]);
        PumpNextCompletion(expected: 2);

        Assert.Same(screen, ScreensManager.CurrentScreen);
        Assert.Equal(2, WorldsManager.WorldInfos.Count);
        Assert.Equal(2, screen.m_worldsListWidget.Items.Count);
    }

    static void PumpNextCompletion(int expected = 1) {
        Assert.True(SpinWait.SpinUntil(() => PendingDispatchCount() == expected, s_timeout));
        Dispatcher.ExecuteActionsOnCurrentThread();
    }

    static int PendingDispatchCount() {
        // 在主线程仍未执行提交时，等待真实后台查询把回调交给 Dispatcher。
        const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Static;
        Lock sync = (Lock)typeof(Dispatcher).GetField("m_sync", fields).GetValue(null);
        lock (sync) {
            object session = typeof(Dispatcher).GetField("m_session", fields).GetValue(null);
            return ((ICollection)session.GetType().GetProperty("Pending").GetValue(session)).Count;
        }
    }

    sealed class Fixture : IDisposable {
        readonly DirectoryInfo m_worlds = Directory.CreateTempSubdirectory("scdev-world-list-");
        readonly string m_originalWorlds = WorldsManager.WorldsDirectoryName;
        readonly ReadOnlyList<WorldInfo> m_originalWorldInfos = WorldsManager.WorldInfos;
        readonly Screen m_originalScreen = ScreensManager.CurrentScreen;
        readonly JsonNode m_originalLanguage = LanguageControl.jsonNode;
        readonly Dictionary<string, List<object>> m_originalAssets = [];

        public Fixture() {
            WorldsManager.WorldsDirectoryName = m_worlds.FullName;
            LanguageControl.jsonNode = JsonNode.Parse("""
                { "WorldPalette": { "Colors": ["白", "浅青", "浅粉", "浅蓝", "浅黄", "浅绿", "浅红", "浅灰", "灰", "青", "紫", "蓝", "棕", "绿", "红", "黑"] } }
                """);
            Dispatcher.Initialize();
            AddAsset("Screens/PlayScreen", """
                <Screen xmlns="runtime-namespace:Game">
                  <ListPanelWidget Name="WorldsList" />
                  <BitmapButtonWidget Name="Play" />
                  <BitmapButtonWidget Name="NewWorld" />
                  <BitmapButtonWidget Name="Properties" />
                </Screen>
                """);
            AddAsset("Widgets/BitmapButtonContents", """
                <CanvasWidget xmlns="runtime-namespace:Game">
                  <RectangleWidget Name="Button.Rectangle" />
                  <RectangleWidget Name="Button.Image" />
                  <LabelWidget Name="Button.Label" />
                  <ClickableWidget Name="Button.Clickable" />
                </CanvasWidget>
                """);
            AddAsset("Dialogs/BusyDialog", """
                <CanvasWidget xmlns="runtime-namespace:Game">
                  <LabelWidget Name="BusyDialog.LargeLabel" />
                  <LabelWidget Name="BusyDialog.SmallLabel" />
                </CanvasWidget>
                """);
        }

        public string CreateWorld(string name) {
            string directory = m_worlds.CreateSubdirectory(name).FullName;
            File.WriteAllText(Path.Combine(directory, "region.dat"), name);
            return directory;
        }

        void AddAsset(string path, string source) {
            ContentManager.Caches.TryGetValue(path, out List<object> existing);
            m_originalAssets.Add(path, existing);
            ContentManager.Caches[path] = [XElement.Parse(source)];
        }

        public void Dispose() {
            Dispatcher.Shutdown();
            ScreensManager.CurrentScreen = m_originalScreen;
            WorldsManager.WorldsDirectoryName = m_originalWorlds;
            LanguageControl.jsonNode = m_originalLanguage;
            WorldsManager.PublishWorldInfos(m_originalWorldInfos.ToArray());
            foreach ((string key, List<object> values) in m_originalAssets) {
                if (values == null) {
                    ContentManager.Caches.TryRemove(key, out _);
                }
                else {
                    ContentManager.Caches[key] = values;
                }
            }
            m_worlds.Delete(recursive: true);
        }
    }
}
