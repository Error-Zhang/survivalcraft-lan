using System.Xml.Linq;
using Engine;
using Game;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class WorldProjectSaveTest : IDisposable {
    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-project-save-");

    string WorldDirectory => "system:" + m_directory.FullName.Replace('\\', '/');
    string ProjectPath => Storage.CombinePaths(WorldDirectory, "Project.xml");

    [Fact]
    public void XmlFailurePreservesThePreviousProjectAndRemovesTheStagedFile() {
        const string original = "<Project Version=\"original\" />";
        Storage.WriteAllText(ProjectPath, original);
        XElement invalid = new("Project", new XElement("Data", new string('a', 32768)), new XElement("Invalid", "\u0001"));

        Assert.Throws<ArgumentException>(() => GameManager.WriteProjectXml(ProjectPath, invalid));

        Assert.Equal(original, Storage.ReadAllText(ProjectPath));
        Assert.Equal("Project.xml", Assert.Single(m_directory.EnumerateFiles()).Name);
    }

    [Fact]
    public void CompleteXmlReplacesThePreviousProjectWithoutLeavingAStagedFile() {
        Storage.WriteAllText(ProjectPath, "<Project Version=\"original\" />");
        XElement project = new("Project", new XAttribute("Version", "updated"), new XElement("Data", "saved"));

        GameManager.WriteProjectXml(ProjectPath, project);

        Assert.True(XNode.DeepEquals(project, XElement.Parse(Storage.ReadAllText(ProjectPath))));
        Assert.Equal("Project.xml", Assert.Single(m_directory.EnumerateFiles()).Name);
    }

    [Fact]
    public void ReplacementFailureRemovesTheStagedFile() {
        string existing = Path.Combine(m_directory.FullName, "Project.xml");
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, "marker"), "existing");
        XElement project = new("Project", new XElement("Data", "saved"));

        Exception failure = Record.Exception(() => GameManager.WriteProjectXml(ProjectPath, project));

        Assert.True(failure is IOException or UnauthorizedAccessException);
        Assert.Empty(m_directory.EnumerateFiles());
        Assert.Equal("existing", File.ReadAllText(Path.Combine(existing, "marker")));
    }

    [Fact]
    public void SnapshotKeepsTheOriginalDirectoryAndSuppressesRecursiveSave() {
        string otherDirectory = Storage.CombinePaths(WorldDirectory, "other");
        SaveGameInfo gameInfo = new() { DirectoryName = WorldDirectory, Marker = "original" };
        using SaveScope scope = new(gameInfo);
        gameInfo.OnCapture = () => {
            if (gameInfo.CaptureCount == 1) {
                gameInfo.DirectoryName = otherDirectory;
                GameManager.SaveProject(waitForCompletion: false, showErrorDialog: false);
            }
        };

        try {
            GameManager.SaveProject(waitForCompletion: false, showErrorDialog: false);
            GameManager.WaitForProjectSave(WorldDirectory);

            Assert.Equal(1, gameInfo.CaptureCount);
            Assert.Equal("original", ReadMarker(ProjectPath));
            Assert.False(Storage.FileExists(Storage.CombinePaths(otherDirectory, "Project.xml")));
        }
        finally {
            GameManager.WaitForProjectSave(otherDirectory);
        }
    }

    [Fact]
    public void FailedQueuedSnapshotPreservesTheFileAndLaterSnapshotStillWrites() {
        const string previous = "<Project Name=\"previous\" />";
        Storage.WriteAllText(ProjectPath, previous);
        SaveGameInfo gameInfo = new() { DirectoryName = WorldDirectory, Marker = "invalid" };
        using SaveScope scope = new(gameInfo);
        List<string> writes = [];
        string beforeSecondWrite = null;
        RecordingXmlHook observer = new(xml => {
            string marker = ReadMarker(xml);
            writes.Add(marker);
            if (marker == "invalid") {
                xml.SetAttributeValue("Invalid", "\u0001");
            }
            else {
                beforeSecondWrite = Storage.ReadAllText(ProjectPath);
            }
        });
        const string hookName = nameof(ModLoader.OnProjectXmlSaved);
        ModsManager.TryGetHook(hookName, out ModsManager.ModHook previousHook);
        ModsManager.ModHook hook = new(hookName);
        hook.Add(observer);
        ModsManager.SetHookForTesting(hookName, hook);
        try {
            GameManager.SaveProject(waitForCompletion: false, showErrorDialog: false);
            gameInfo.Marker = "complete";
            GameManager.SaveProject(waitForCompletion: false, showErrorDialog: false);
            GameManager.WaitForProjectSave(WorldDirectory);

            Assert.Equal(["invalid", "complete"], writes);
            Assert.Equal(previous, beforeSecondWrite);
            Assert.Equal("complete", ReadMarker(ProjectPath));
            Assert.Empty(m_directory.EnumerateFiles("*.tmp"));
        }
        finally {
            try {
                GameManager.WaitForProjectSave(WorldDirectory);
            }
            finally {
                if (previousHook == null) {
                    ModsManager.RemoveHookForTesting(hookName);
                }
                else {
                    ModsManager.SetHookForTesting(hookName, previousHook);
                }
            }
        }
    }

    [Fact]
    public void ClosingWaitsForTheXmlWriteBeforeStoppingNetworkAndNotifyingDisposal() {
        TimeSpan timeout = TimeSpan.FromSeconds(10);
        SaveGameInfo gameInfo = new() { DirectoryName = WorldDirectory, Marker = "completed" };
        using SaveScope scope = new(gameInfo);
        using ManualResetEventSlim enteredSaveHook = new();
        using ManualResetEventSlim allowWrite = new();
        using ManualResetEventSlim startedClose = new();
        using ManualResetEventSlim enteredNetworkStop = new();
        string networkStopMarker = null;
        string disposedMarker = null;
        Exception closeError = null;
        List<string> notifications = [];
        RecordingXmlHook observer = new(_ => {
            enteredSaveHook.Set();
            allowWrite.Wait(timeout);
        });
        const string hookName = nameof(ModLoader.OnProjectXmlSaved);
        ModsManager.TryGetHook(hookName, out ModsManager.ModHook previousHook);
        ModsManager.ModHook hook = new(hookName);
        hook.Add(observer);
        Action previousStop = NetworkManager.StopAction;
        RelayHostCodeStatus previousRelayStatus = NetworkManager.RelayHostCodeStatus;
        CommunityServerManager.Info previousCommunity = CommunityServerManager.CurrentChineseInfo;
        Thread closingThread = new(() => {
            startedClose.Set();
            closeError = Record.Exception(GameManager.DisposeProject);
        }) { IsBackground = true };
        bool closeStarted = false;

        void OnDisposed(Project project) {
            Assert.Same(scope.Project, project);
            notifications.Add("disposed");
            disposedMarker = ReadMarker(ProjectPath);
            GameManager.SaveProject(waitForCompletion: false, showErrorDialog: false);
        }

        try {
            CommunityServerManager.CurrentChineseInfo = new(CommunityServerManager.Type.Chinese, "Test", $"https://{Guid.NewGuid():N}.invalid");
            NetworkManager.StopAction = () => {
                enteredNetworkStop.Set();
                notifications.Add("stop");
                networkStopMarker = ReadMarker(ProjectPath);
            };
            GameManager.ProjectDisposed += OnDisposed;
            ModsManager.SetHookForTesting(hookName, hook);

            GameManager.SaveProject(waitForCompletion: false, showErrorDialog: false);
            Assert.True(enteredSaveHook.Wait(timeout));
            NetworkManager.IsServerRunningFunc = static () => true;
            closingThread.Start();
            closeStarted = true;
            Assert.True(startedClose.Wait(timeout));
            Assert.True(SpinWait.SpinUntil(() => enteredNetworkStop.IsSet
                || (closingThread.ThreadState & ThreadState.WaitSleepJoin) != 0, timeout));
            Assert.False(enteredNetworkStop.IsSet);
            Assert.Same(scope.Project, GameManager.Project);

            allowWrite.Set();
            Assert.True(closingThread.Join(timeout));
            Assert.Null(closeError);
            Assert.Equal(["stop", "disposed"], notifications);
            Assert.Equal("completed", networkStopMarker);
            Assert.Equal("completed", disposedMarker);
            Assert.Equal(1, gameInfo.CaptureCount);
            Assert.Null(GameManager.Project);
        }
        finally {
            allowWrite.Set();
            try {
                if (closeStarted) {
                    Assert.True(closingThread.Join(timeout));
                }
                GameManager.WaitForProjectSave(WorldDirectory);
            }
            finally {
                GameManager.ProjectDisposed -= OnDisposed;
                NetworkManager.StopAction = previousStop;
                NetworkManager.RelayHostCodeStatus = previousRelayStatus;
                CommunityServerManager.CurrentChineseInfo = previousCommunity;
                if (previousHook == null) {
                    ModsManager.RemoveHookForTesting(hookName);
                }
                else {
                    ModsManager.SetHookForTesting(hookName, previousHook);
                }
            }
        }
    }

    public void Dispose() => m_directory.Delete(recursive: true);

    static string ReadMarker(string path) => ReadMarker(XElement.Parse(Storage.ReadAllText(path)));

    static string ReadMarker(XElement xml) => (string)xml.Element("Subsystems")?.Element("Values")?.Element("Value")?.Attribute("Value");

    static DatabaseObject CreateTemplate(string name) {
        DatabaseObjectType type = new("SaveTestTemplate", false);
        type.InitializeRelations(null, null, null);
        return new DatabaseObject(type, name);
    }

    sealed class SaveScope : IDisposable {
        readonly Project m_previousProject = GameManager.m_project;
        readonly SubsystemUpdate m_previousUpdate = GameManager.m_subsystemUpdate;
        readonly WorldInfo m_previousWorld = GameManager.m_worldInfo;
        readonly Func<bool> m_previousServer = NetworkManager.IsServerRunningFunc;
        public Project Project { get; }

        public SaveScope(SaveGameInfo gameInfo) {
            Project = new SaveProject();
            gameInfo.m_valuesDictionary = new ValuesDictionary { DatabaseObject = CreateTemplate("GameInfo") };
            Project.RegisterSubsystem(gameInfo);
            GameManager.m_project = Project;
            NetworkManager.IsServerRunningFunc = static () => false;
        }

        public void Dispose() {
            GameManager.m_project = m_previousProject;
            GameManager.m_subsystemUpdate = m_previousUpdate;
            GameManager.m_worldInfo = m_previousWorld;
            NetworkManager.IsServerRunningFunc = m_previousServer;
        }
    }

    sealed class SaveProject : Project {
        public override DatabaseObject ProjectTemplate { get; } = CreateTemplate("SaveTest");
    }

    sealed class SaveGameInfo : SubsystemGameInfo {
        public string Marker { get; set; }
        public Action OnCapture { get; set; }
        public int CaptureCount { get; private set; }

        public override void Save(ValuesDictionary valuesDictionary) {
            CaptureCount++;
            valuesDictionary.SetValue("Marker", Marker);
            OnCapture?.Invoke();
        }
    }

    sealed class RecordingXmlHook(Action<XElement> onSave) : ModLoader {
        public override void OnProjectXmlSaved(XElement xElement) => onSave(xElement);
    }
}
