using Engine;
using Game;
using Game.Network;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class PickableRegistrationTest {
    [Fact]
    public void DetachedCandidatesAndHookVetoesDoNotHoldIds() {
        using BlockRegistryFixture blockRegistry = BlockRegistryFixture.Install();
        SubsystemPickables pickables = CreateSubsystem();
        Pickable detached = CreateCandidate(pickables);
        Pickable vetoed = CreateCandidate(pickables, 1);
        int added = 0;
        pickables.PickableAdded += _ => added++;

        using (HookScope hook = new(nameof(ModLoader.OnPickableAdded), new RegistrationHook(_ => null))) {
            Assert.Null(pickables.AddPickable(vetoed));
        }

        Assert.Equal(0, detached.Id);
        Assert.Equal(1, pickables.FindAvailableId());
        Assert.Empty(pickables.Pickables);
        Assert.Equal(0, added);
        Assert.Same(detached, pickables.AddPickable(detached));
        Assert.Equal(1, detached.Id);
        Assert.Equal(1, added);
    }

    [Fact]
    public void ReplacementKeepsExplicitIdAndOnlyRegisteredActorCanBeRemoved() {
        using BlockRegistryFixture blockRegistry = BlockRegistryFixture.Install();
        SubsystemPickables pickables = CreateSubsystem();
        Pickable original = CreateCandidate(pickables, 1);
        Pickable replacement = CreateCandidate(pickables, 42);
        using HookScope hook = new(nameof(ModLoader.OnPickableAdded), new RegistrationHook(_ => replacement));
        Pickable notified = null;
        pickables.PickableAdded += pickable => notified = pickable;

        Assert.Same(replacement, pickables.AddPickable(original));

        Assert.Equal(1, replacement.Id);
        Assert.Same(replacement, notified);
        Assert.Same(replacement, Assert.Single(pickables.Pickables));
        Assert.True(pickables.PickableAction(1, item => Assert.Same(replacement, item)));
        Assert.False(pickables.PickableAction(42, null, requestSync: false));
        Assert.False(pickables.RemovePickable(original));
        Assert.Throws<InvalidOperationException>(() => replacement.Id = 3);
        Assert.True(pickables.RemovePickable(replacement));
        Assert.Equal(1, pickables.FindAvailableId());
    }

    [Fact]
    public void RepeatedAddIsIdempotentAndDuplicateActorCannotReleaseLiveId() {
        using BlockRegistryFixture blockRegistry = BlockRegistryFixture.Install();
        SubsystemPickables pickables = CreateSubsystem();
        Pickable first = CreateCandidate(pickables, 1);
        Pickable duplicate = CreateCandidate(pickables, 1);
        int added = 0;
        pickables.PickableAdded += _ => added++;

        Assert.Same(first, pickables.AddPickable(first));
        Assert.Same(first, pickables.AddPickable(first));
        Assert.Null(pickables.AddPickable(duplicate));
        Assert.False(pickables.RemovePickable(duplicate));

        Assert.Equal(1, added);
        Assert.Equal(2, pickables.FindAvailableId());
        Assert.True(pickables.PickableAction(1, item => Assert.Same(first, item)));
        Assert.True(pickables.RemovePickable(first));
        Assert.Equal(1, pickables.FindAvailableId());
    }

    [Fact]
    public void RepeatedNetworkCreateUpdatesTheSameActorWithTheServerId() {
        using BlockRegistryFixture blockRegistry = BlockRegistryFixture.Install();
        const int serverId = 100_000;
        SubsystemPickables pickables = CreateSubsystem();
        Pickable incoming = new() { Id = serverId, Value = 1, Count = 1 };
        Func<bool> previousClient = NetworkManager.IsClientRunningFunc;
        try {
            NetworkManager.IsClientRunningFunc = static () => true;
            PickablePacketHelpers.UpsertPickable(pickables, incoming);
            Pickable registered = Assert.Single(pickables.Pickables);
            incoming.Count = 3;

            PickablePacketHelpers.UpsertPickable(pickables, incoming);

            Assert.Same(registered, Assert.Single(pickables.Pickables));
            Assert.Equal(serverId, registered.Id);
            Assert.Equal(3, registered.Count);
            PickablePacketHelpers.RemovePickable(pickables, serverId, playSound: false);
            Assert.Empty(pickables.Pickables);
        }
        finally {
            NetworkManager.IsClientRunningFunc = previousClient;
        }
    }

    [Fact]
    public void NetworkRemovalKeepsOldIdWhenRemovedCallbackRegistersTheActorAgain() {
        using BlockRegistryFixture blockRegistry = BlockRegistryFixture.Install();
        SubsystemPickables pickables = CreateSubsystem();
        Pickable actor = CreateCandidate(pickables, 1);
        DeletePublicationHook publication = new();
        using HookScope hook = new(nameof(ModLoader.OnNetworkPickableDeleted), publication);
        pickables.AddPickable(actor);
        pickables.PickableRemoved += removed => {
            Assert.Equal(1, Assert.Single(publication.Packets).m_id);
            Assert.False(pickables.PickableAction(1, null, requestSync: false));
            removed.Id = 2;
            removed.ToRemove = false;
            Assert.Same(removed, pickables.AddPickable(removed));
        };

        actor.ToRemove = true;
        pickables.Update(0f);

        Assert.Equal(1, Assert.Single(publication.Packets).m_id);
        Assert.True(pickables.PickableAction(2, item => Assert.Same(actor, item)));
        Assert.Equal(1, pickables.FindAvailableId());
    }

    static SubsystemPickables CreateSubsystem() => new() {
        m_subsystemGameInfo = new SubsystemGameInfo { TotalElapsedGameTime = 10 }
    };

    static Pickable CreateCandidate(SubsystemPickables pickables, int? id = null) =>
        pickables.CreatePickable(id, 1, 1, Vector3.Zero, Vector3.Zero, null, null);

    sealed class RegistrationHook(Func<Pickable, Pickable> apply) : ModLoader {
        public override void OnPickableAdded(SubsystemPickables subsystem, ref Pickable pickable, ValuesDictionary savedValues) =>
            pickable = apply(pickable);
    }

    sealed class DeletePublicationHook : ModLoader {
        public List<PickableDeletePacket> Packets { get; } = [];

        public override void OnNetworkPickableDeleted(Pickable pickable) => Packets.Add(new PickableDeletePacket(pickable));
    }

    sealed class HookScope : IDisposable {
        readonly string m_name;
        readonly ModsManager.ModHook m_previous;

        public HookScope(string name, ModLoader loader) {
            m_name = name;
            ModsManager.TryGetHook(m_name, out m_previous);
            ModsManager.ModHook hook = new(m_name);
            hook.Add(loader);
            ModsManager.SetHookForTesting(m_name, hook);
        }

        public void Dispose() {
            if (m_previous == null) {
                ModsManager.RemoveHookForTesting(m_name);
            }
            else {
                ModsManager.SetHookForTesting(m_name, m_previous);
            }
        }
    }
}
