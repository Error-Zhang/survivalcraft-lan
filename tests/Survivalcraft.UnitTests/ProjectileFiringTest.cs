using Engine;
using Game;
using Game.Network;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class ProjectileFiringTest {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FireReturnsRegisteredReplacementAndPublishesOnlyOnHost(bool client) {
        using Fixture fixture = new(client);
        Projectile replacement = new ReplacementProjectile {
            Value = 2,
            Position = new Vector3(7f, 12f, 8f),
            Velocity = new Vector3(0f, 5f, 0f)
        };
        fixture.Mod.Replace = _ => replacement;
        Projectile added = null;
        fixture.Subsystem.ProjectileAdded += projectile => added = projectile;

        Projectile result = fixture.Subsystem.FireProjectile(1, Vector3.One, Vector3.UnitX, Vector3.Zero, null, fromNetwork: client);

        Assert.Same(replacement, result);
        Assert.Same(replacement, added);
        Assert.Same(replacement, Assert.Single(fixture.Subsystem.Projectiles));
        Assert.Same(replacement, Assert.Single(fixture.Behavior.Fired));
        if (client) {
            Assert.Empty(fixture.Mod.Published);
        }
        else {
            (Projectile projectile, ProjectilePacket packet) = Assert.Single(fixture.Mod.Published);
            Assert.Same(replacement, projectile);
            Assert.True(packet.m_isFireProjectile);
            Assert.Equal(replacement.Value, packet.m_value);
            Assert.Equal(replacement.Position, packet.m_position);
            Assert.Equal(replacement.Velocity, packet.m_velocity);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GenericFactoryReturnsRegisteredActorOfDifferentSubtype(bool fire) {
        using Fixture fixture = new();
        Projectile replacement = new ReplacementProjectile { Value = 2 };
        fixture.Mod.Replace = _ => replacement;

        Projectile result = fire
            ? fixture.Subsystem.FireProjectile<RequestedProjectile>(1, Vector3.One, Vector3.UnitX, Vector3.Zero, null)
            : fixture.Subsystem.AddProjectile<RequestedProjectile>(1, Vector3.One, Vector3.UnitX, Vector3.Zero, null);

        Assert.IsType<RequestedProjectile>(fixture.Mod.Candidate);
        Assert.Same(replacement, result);
        Assert.Same(replacement, Assert.Single(fixture.Subsystem.Projectiles));
        Assert.Empty(fixture.Mod.Published);
    }

    [Fact]
    public void VetoLeavesNoProjectileOrPublication() {
        using Fixture fixture = new();
        fixture.Mod.Replace = _ => null;

        Projectile result = fixture.Subsystem.FireProjectile(1, Vector3.One, Vector3.UnitX, Vector3.Zero, null);

        Assert.Null(result);
        Assert.Empty(fixture.Subsystem.Projectiles);
        Assert.Empty(fixture.Behavior.Fired);
        Assert.Empty(fixture.Mod.Published);
    }

    [Fact]
    public void RepeatedAddUpdatesAndSavesTheInstanceOnceAndReleasesItOnRemoval() {
        using Fixture fixture = new();
        CountingProjectile actor = new() { Value = 2 };
        fixture.Mod.Replace = candidate => candidate;
        int added = 0;
        int removed = 0;
        fixture.Subsystem.ProjectileAdded += _ => added++;
        fixture.Subsystem.ProjectileRemoved += _ => removed++;
        fixture.Subsystem.m_subsystemGameInfo.TotalElapsedGameTime = 1;

        Assert.Same(actor, fixture.Subsystem.AddProjectile(actor));
        fixture.Subsystem.m_subsystemGameInfo.TotalElapsedGameTime = 2;
        Assert.Null(fixture.Subsystem.AddProjectile(actor));
        Assert.Null(fixture.Subsystem.FireProjectileFast(actor));
        fixture.Subsystem.Update(1);
        ValuesDictionary save = new();
        fixture.Subsystem.Save(save);

        Assert.Equal(1, actor.CreationTime);
        Assert.Equal(1, actor.Updates);
        Assert.Single(save.GetValue<ValuesDictionary>("Projectiles").Values);
        Assert.Equal(1, added);
        Assert.Empty(fixture.Behavior.Fired);

        actor.ToRemove = true;
        fixture.Subsystem.Update(1);
        Assert.Empty(fixture.Subsystem.Projectiles);
        Assert.Equal(1, removed);
        actor.ToRemove = false;
        Assert.Same(actor, fixture.Subsystem.AddProjectile(actor));
        Assert.Equal(2, added);
    }

    [Fact]
    public void HookCannotFireOrPublishAnAlreadyRegisteredActorAgain() {
        using Fixture fixture = new();
        Projectile actor = new ReplacementProjectile { Value = 2 };
        fixture.Mod.Replace = _ => actor;
        int added = 0;
        fixture.Subsystem.ProjectileAdded += _ => added++;

        Assert.Same(actor, fixture.Subsystem.FireProjectile(1, Vector3.One, Vector3.UnitX, Vector3.Zero, null));
        Assert.Null(fixture.Subsystem.FireProjectile(1, Vector3.One, Vector3.UnitX, Vector3.Zero, null));

        Assert.Same(actor, Assert.Single(fixture.Subsystem.Projectiles));
        Assert.Same(actor, Assert.Single(fixture.Behavior.Fired));
        Assert.Same(actor, Assert.Single(fixture.Mod.Published).Projectile);
        Assert.Equal(1, added);
    }

    sealed class RequestedProjectile : Projectile { }

    sealed class ReplacementProjectile : Projectile { }

    sealed class CountingProjectile : Projectile {
        public int Updates { get; private set; }

        public override void Update(float dt) => Updates++;
    }

    sealed class RecordingBehavior : SubsystemBlockBehavior {
        public List<Projectile> Fired { get; } = [];

        public override void OnFiredAsProjectile(Projectile projectile) => Fired.Add(projectile);
    }

    sealed class FiringMod : ModLoader {
        public Func<Projectile, Projectile> Replace { get; set; }
        public Projectile Candidate { get; private set; }
        public List<(Projectile Projectile, ProjectilePacket Packet)> Published { get; } = [];

        public override void OnProjectileAdded(SubsystemProjectiles subsystem, ref Projectile projectile, ValuesDictionary savedValues) {
            Candidate = projectile;
            projectile = Replace(projectile);
        }

        public override void OnNetworkProjectileFired(Projectile projectile, bool isFireProjectile) =>
            Published.Add((projectile, new ProjectilePacket(projectile, isFireProjectile)));
    }

    sealed class Fixture : IDisposable {
        const string AddHook = nameof(ModLoader.OnProjectileAdded);
        const string NetworkHook = nameof(ModLoader.OnNetworkProjectileFired);
        readonly Func<bool> m_previousClient = NetworkManager.IsClientRunningFunc;
        readonly ModsManager.ModHook m_previousAdd;
        readonly ModsManager.ModHook m_previousNetwork;
        readonly BlockRegistryFixture m_registry = BlockRegistryFixture.Install((1, new CubeBlock()), (2, new CubeBlock()));
        readonly Terrain m_terrain = new();

        public Fixture(bool client = false) {
            NetworkManager.IsClientRunningFunc = () => client;
            m_previousAdd = SetHook(AddHook);
            m_previousNetwork = SetHook(NetworkHook);
            Subsystem = new() {
                m_subsystemGameInfo = new SubsystemGameInfo(),
                m_subsystemTerrain = new SubsystemTerrain { Terrain = m_terrain },
                m_subsystemBlockBehaviors = new SubsystemBlockBehaviors { m_blockBehaviorsByContents = [[], [], [Behavior]] }
            };
        }

        public FiringMod Mod { get; } = new();
        public RecordingBehavior Behavior { get; } = new();
        public SubsystemProjectiles Subsystem { get; }

        ModsManager.ModHook SetHook(string name) {
            ModsManager.TryGetHook(name, out ModsManager.ModHook previous);
            ModsManager.ModHook hook = new(name);
            hook.Add(Mod);
            ModsManager.SetHookForTesting(name, hook);
            return previous;
        }

        static void RestoreHook(string name, ModsManager.ModHook previous) {
            if (previous == null) {
                ModsManager.RemoveHookForTesting(name);
            }
            else {
                ModsManager.SetHookForTesting(name, previous);
            }
        }

        public void Dispose() {
            RestoreHook(AddHook, m_previousAdd);
            RestoreHook(NetworkHook, m_previousNetwork);
            NetworkManager.IsClientRunningFunc = m_previousClient;
            m_terrain.Dispose();
            m_registry.Dispose();
        }
    }
}
