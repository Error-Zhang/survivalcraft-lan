using Engine;
using Game;
using Game.Network;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class OfflinePlayerRestorationTest {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidPlayerFileIsRejectedBeforeConstructingPlayerData(bool nullData) {
        using Fixture fixture = new();
        Guid guid = Guid.NewGuid();
        string path = fixture.WriteSnapshot(guid, new ValuesDictionary { { "Entity", new ValuesDictionary() } });
        if (nullData) {
            Storage.WriteAllText(path, """{"Data":["string",null]}""");
        }
        PlayerData restored = null;
        void Restore() => fixture.Network.MakePlayerOnline(guid, out restored);

        if (nullData) {
            Assert.Throws<InvalidDataException>(Restore);
        }
        else {
            Assert.Contains("Data", Assert.Throws<InvalidOperationException>(Restore).Message);
        }

        Assert.Null(restored);
        Assert.Equal(0, fixture.Project.PlayerWidgetLookups);
        Assert.Empty(fixture.Players.PlayersData);
        Assert.True(Storage.FileExists(path));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void AttachmentFailureReleasesAnUnpublishedEntityButLeavesAPublishedEntityOwnedByTheProject(
        bool published,
        bool binary
    ) {
        using Fixture fixture = new();
        Guid guid = Guid.NewGuid();
        string path = fixture.WriteEntitySnapshot(guid, id: 42, binary);
        Entity resident = new() { m_project = fixture.Project, m_components = [], Id = 42 };
        fixture.Project.AddEntity(resident);
        ClientSession session = fixture.AddPlayer(guid, playerIndex: 3);
        InvalidOperationException expected = new("模拟挂接回调失败。");
        if (published) {
            fixture.Project.EntityAdded += (_, _) => throw expected;
        }
        else {
            fixture.Project.BeforeEntityAdded += (_, _) => throw expected;
        }
        Entity restored = null;

        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => fixture.Network.MakePlayerEntityOnline(session, out restored)));

        Assert.Null(restored);
        Assert.Same(resident, fixture.Project.FindEntity(42));
        ProbeComponent component = Assert.Single(fixture.Components);
        Assert.Equal(0, component.IdWhileLoading);
        Assert.Equal(published ? 0 : 1, component.Disposals);
        Assert.Equal(published, component.Entity.IsAddedToProject);
        Assert.Equal(published ? component.Entity : null, fixture.Project.FindEntity(component.Entity.Id));
        Assert.True(Storage.FileExists(path));
    }

    [Fact]
    public void SuccessfulRestorationPrefersJsonAndPublishesTheNewWorldId() {
        using Fixture fixture = new();
        Guid guid = Guid.NewGuid();
        string binary = fixture.WriteEntitySnapshot(guid, id: 42, binary: true, marker: "binary");
        string json = fixture.WriteEntitySnapshot(guid, id: 42, marker: "json");
        Entity resident = new() { m_project = fixture.Project, m_components = [], Id = 42 };
        fixture.Project.AddEntity(resident);
        ClientSession session = fixture.AddPlayer(guid, playerIndex: 3);

        Assert.True(fixture.Network.MakePlayerEntityOnline(session, out Entity restored));

        Assert.Same(resident, fixture.Project.FindEntity(42));
        Assert.NotEqual(42, restored.Id);
        Assert.Same(restored, fixture.Project.FindEntity(restored.Id));
        Assert.Equal("json", Assert.Single(fixture.Components).Marker);
        Assert.True(Storage.FileExists(binary));
        Assert.True(Storage.FileExists(json));
    }

    sealed class Fixture : IDisposable {
        const string ProbeClassName = "Test.OfflinePlayerProbe";
        readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-offline-player-");
        readonly Func<bool> m_previousClient = NetworkManager.IsClientRunningFunc;
        public TrackingProject Project { get; } = new();
        public SubsystemPlayers Players { get; } = new();
        public SubsystemNetwork Network { get; } = new();
        public List<ProbeComponent> Components { get; } = [];
        readonly DatabaseObject m_entityTemplate;

        public Fixture() {
            string worldDirectory = "system:" + m_directory.FullName.Replace('\\', '/');
            GameDatabase database = new(YamlGameDatabaseTest.BuildBuiltInDatabase(), new Dictionary<string, TemplateTypeBinding> {
                [ProbeClassName] = new(typeof(ProbeComponent), () => {
                    ProbeComponent component = new();
                    Components.Add(component);
                    return component;
                })
            });
            m_entityTemplate = new DatabaseObject(database.EntityTemplateType, "OfflinePlayerProbe") { NestingParent = database.Database.Root };
            DatabaseObject member = new(database.MemberComponentTemplateType, "Probe") { NestingParent = m_entityTemplate };
            member.SetNestedValue("Class", ProbeClassName);
            member.SetNestedValue("IsOptional", false);
            member.SetNestedValue("LoadOrder", 0);
            member.SetNestedValue("Marker", string.Empty);
            Project.m_gameDatabase = database;
            Project.RegisterSubsystem(Players);
            Project.RegisterSubsystem(new SubsystemTerrain());
            Project.RegisterSubsystem(new SubsystemGameInfo { DirectoryName = worldDirectory });
            Project.RegisterSubsystem(Network);
            Network.Load(new ValuesDictionary());
            NetworkManager.IsClientRunningFunc = static () => false;
        }

        public ClientSession AddPlayer(Guid guid, int playerIndex) {
            Players.m_playersData.Add(new PlayerData { PlayerIndex = playerIndex });
            return new ClientSession { PlayerIndex = playerIndex, NetworkGuid = guid };
        }

        public string WriteEntitySnapshot(Guid guid, int id, bool binary = false, string marker = "snapshot") {
            ValuesDictionary savedEntity = new();
            EntityData data = new() {
                Id = id,
                ValuesDictionary = new() {
                    { "Probe", new ValuesDictionary { { "Marker", marker } } }
                }
            };
            data.ValuesDictionary.DatabaseObject = m_entityTemplate;
            data.Save(savedEntity);
            return WriteSnapshot(guid, new ValuesDictionary { { "Entity", savedEntity } }, binary);
        }

        public string WriteSnapshot(Guid guid, ValuesDictionary snapshot, bool binary = false) {
            string directory = Storage.CombinePaths(Network.m_subsystemGameInfo.DirectoryName, "PlayerEntities");
            Storage.CreateDirectory(directory);
            string path = Storage.CombinePaths(directory, $"{guid}.{(binary ? "dat" : "json")}");
            if (binary) {
                Storage.WriteAllBytes(path, snapshot.ToMessagePack());
            }
            else {
                Storage.WriteAllText(path, snapshot.ToJsonText());
            }
            return path;
        }

        public void Dispose() {
            NetworkManager.IsClientRunningFunc = m_previousClient;
            try {
                Project.Dispose();
            }
            finally {
                m_directory.Delete(recursive: true);
            }
        }
    }

    sealed class TrackingProject : Project {
        public int PlayerWidgetLookups { get; private set; }

        public override T FindSubsystem<T>(bool throwOnError) {
            if (typeof(T) == typeof(SubsystemGameWidgets)) {
                PlayerWidgetLookups++;
            }
            return base.FindSubsystem<T>(throwOnError);
        }
    }

    sealed class ProbeComponent : Component {
        public int Disposals { get; private set; }
        public int IdWhileLoading { get; private set; }
        public string Marker { get; private set; }

        public override void Load(ValuesDictionary valuesDictionary) {
            IdWhileLoading = Entity.Id;
            Marker = valuesDictionary.GetValue<string>("Marker");
        }

        public override void Dispose() => Disposals++;
    }
}
