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

    sealed class RequestedProjectile : Projectile { }

    sealed class ReplacementProjectile : Projectile { }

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
            ModsManager.ModHooks.TryGetValue(name, out ModsManager.ModHook previous);
            ModsManager.ModHook hook = new(name);
            hook.Add(Mod);
            ModsManager.ModHooks[name] = hook;
            return previous;
        }

        static void RestoreHook(string name, ModsManager.ModHook previous) {
            if (previous == null) {
                ModsManager.ModHooks.Remove(name);
            }
            else {
                ModsManager.ModHooks[name] = previous;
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
