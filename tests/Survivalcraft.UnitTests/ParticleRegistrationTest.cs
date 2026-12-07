using System.Runtime.CompilerServices;
using Engine;
using Engine.Graphics;
using Engine.Media;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class ParticleRegistrationTest {
    [Fact]
    public void NestedReportsInBothWorldsKeepEveryDemandWithItsRegistration() {
        using SubsystemParticles world = CreateWorld();
        using SubsystemParticles otherWorld = CreateWorld();
        TexturedBatchKey key = CreateKey();
        ProbeParticle sameWorld = new() { Report = entries => entries.Add(Entry(key, 8)) };
        ProbeParticle other = new() { Report = entries => entries.Add(Entry(key, 12)) };
        ProbeParticle outer = new() {
            Report = entries => {
                entries.Add(Entry(key, 4));
                world.AddParticleSystem(sameWorld);
                otherWorld.AddParticleSystem(other);
                entries.Add(Entry(key, 16));
            }
        };
        world.AddParticleSystem(outer);

        Assert.Equal((28, 42), world.BatchDemand[key]);
        Assert.Equal((12, 18), otherWorld.BatchDemand[key]);
        world.RemoveParticleSystem(outer);
        Assert.Equal((8, 12), world.BatchDemand[key]);
        Assert.Equal((12, 18), otherWorld.BatchDemand[key]);
    }

    [Fact]
    public void AnAddedCallbackCanReplaceItsRegistrationWithoutDoubleBooking() {
        using SubsystemParticles world = CreateWorld();
        TexturedBatchKey key = CreateKey();
        ProbeParticle particle = new() { Report = entries => entries.Add(Entry(key, 4)) };
        int additions = 0;
        particle.Added = () => {
            if (++additions == 1) {
                world.RemoveParticleSystem(particle);
                world.AddParticleSystem(particle);
            }
        };

        world.AddParticleSystem(particle);

        Assert.Equal(2, additions);
        Assert.Same(particle, Assert.Single(world.ParticleSystems));
        Assert.Equal((4, 6), world.BatchDemand[key]);
        world.RemoveParticleSystem(particle);
        Assert.Empty(world.BatchDemand);
        Assert.Null(particle.SubsystemParticles);
    }

    [Fact]
    public void AReentrantUpdateDoesNotSimulateAnEffectBeforeItsAttachmentFinishes() {
        using SubsystemParticles world = CreateWorld();
        int simulations = 0;
        ProbeParticle pending = new() {
            Added = () => world.Update(0f),
            Simulation = _ => {
                simulations++;
                return false;
            }
        };

        world.AddParticleSystem(pending);
        Assert.Equal(0, simulations);

        world.Update(0f);
        Assert.Equal(1, simulations);
    }

    [Fact]
    public void RemovalUsesTheOriginalDemandAndCanReenterBeforeMovingToAnotherWorld() {
        using SubsystemParticles world = CreateWorld();
        using SubsystemParticles otherWorld = CreateWorld();
        TexturedBatchKey key = CreateKey();
        ProbeParticle survivor = new() { Report = entries => entries.Add(Entry(key, 8)) };
        ProbeParticle particle = new() { Report = entries => entries.Add(Entry(key, 4)) };
        int removals = 0;
        particle.Removed = () => {
            if (++removals == 1) {
                world.RemoveParticleSystem(particle);
                particle.Report = entries => entries.Add(Entry(key, 16));
                otherWorld.AddParticleSystem(particle);
            }
        };
        world.AddParticleSystem(survivor);
        world.AddParticleSystem(particle);

        world.RemoveParticleSystem(particle);

        Assert.Equal(1, removals);
        Assert.Same(survivor, Assert.Single(world.ParticleSystems));
        Assert.Same(particle, Assert.Single(otherWorld.ParticleSystems));
        Assert.Same(otherWorld, particle.SubsystemParticles);
        Assert.Equal((8, 12), world.BatchDemand[key]);
        Assert.Equal((16, 24), otherWorld.BatchDemand[key]);
    }

    [Fact]
    public void UpdateSkipsReplacedRegistrationsAndKeepsNewSystemsForTheNextPass() {
        using SubsystemParticles world = CreateWorld();
        ProbeParticle added = new();
        ProbeParticle replaced = new();
        ProbeParticle first = new();
        List<string> trace = [];
        first.Simulation = dt => {
            Assert.Equal(0.25f, dt);
            trace.Add("first");
            if (!world.ContainsParticleSystem(added)) {
                world.RemoveParticleSystem(replaced);
                world.AddParticleSystem(replaced);
                world.AddParticleSystem(added);
                world.Update(0);
            }
            return false;
        };
        replaced.Simulation = _ => {
            trace.Add("replaced");
            return false;
        };
        added.Simulation = _ => {
            trace.Add("added");
            return false;
        };
        world.AddParticleSystem(first);
        world.AddParticleSystem(replaced);

        world.Update(1f);
        Assert.Equal(["first"], trace);

        world.Update(1f);
        Assert.Equal(["first", "first", "replaced", "added"], trace);
    }

    [Fact]
    public void OldCompletionDoesNotRemoveTheReplacementRegisteredLaterInTheFrame() {
        using SubsystemParticles world = CreateWorld();
        ProbeParticle completed = new() { Simulation = _ => true };
        ProbeParticle replaces = new() {
            Simulation = _ => {
                world.RemoveParticleSystem(completed);
                world.AddParticleSystem(completed);
                return true;
            }
        };
        world.AddParticleSystem(completed);
        world.AddParticleSystem(replaces);

        world.Update(1f);

        Assert.Same(completed, Assert.Single(world.ParticleSystems));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FailedAttachmentClearsOwnershipAndDemandBeforeRetry(bool failOnAdded) {
        using SubsystemParticles world = CreateWorld();
        TexturedBatchKey key = CreateKey();
        ProbeParticle particle = new() {
            Added = failOnAdded ? ThrowFailure : null,
            Report = entries => {
                entries.Add(Entry(key, 12));
                ThrowFailure();
            }
        };

        Assert.Throws<InvalidOperationException>(() => world.AddParticleSystem(particle));
        Assert.Empty(world.ParticleSystems);
        Assert.Empty(world.BatchDemand);
        Assert.Null(particle.SubsystemParticles);

        particle.Added = null;
        particle.Report = entries => entries.Add(Entry(key, 4));
        world.AddParticleSystem(particle);
        Assert.Equal((4, 6), world.BatchDemand[key]);
    }

    [Fact]
    public void MovingOrDisposingAnEffectClearsItsOldRendererBatches() {
        using SubsystemParticles world = CreateWorld();
        using SubsystemParticles otherWorld = CreateWorld();
        TexturedBatchKey key = CreateKey();
        HitValueParticleSystem effect = new(Vector3.Zero, Vector3.Zero, Color.White, "1", randomizeVelocity: false) {
            Texture = key.Texture
        };
        world.AddParticleSystem(effect);
        effect.AdditiveBatch = world.PrimitivesRenderer.TexturedBatch(key.Texture, blendState: BlendState.Additive);
        effect.AlphaBlendedBatch = world.PrimitivesRenderer.TexturedBatch(key.Texture);
        effect.m_batch = (FontBatch3D)RuntimeHelpers.GetUninitializedObject(typeof(FontBatch3D));
        effect.m_sink = new VectorFontSink3D(world.PrimitivesRenderer, SamplerState.PointClamp, 0, DepthStencilState.None);

        world.RemoveParticleSystem(effect);
        otherWorld.AddParticleSystem(effect);

        Assert.Null(effect.AdditiveBatch);
        Assert.Null(effect.AlphaBlendedBatch);
        Assert.Null(effect.m_batch);
        Assert.Null(effect.m_sink);
        Assert.Empty(world.BatchDemand);
        Assert.Equal(2, otherWorld.BatchDemand.Count);

        otherWorld.Dispose();
        Assert.Null(effect.SubsystemParticles);
        Assert.Empty(otherWorld.ParticleSystems);
        Assert.Empty(otherWorld.BatchDemand);
        Assert.Throws<ObjectDisposedException>(() => otherWorld.AddParticleSystem(effect));
    }

    static void ThrowFailure() => throw new InvalidOperationException("模拟粒子挂载失败。");

    static SubsystemParticles CreateWorld() => new() { m_subsystemTime = new SubsystemTime { m_gameTimeDelta = 0.25f } };

    static TexturedBatchKey CreateKey() => new(
        (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D)), true, 0,
        DepthStencilState.DepthRead, null, BlendState.Additive, SamplerState.PointClamp);

    static BatchDemandEntry Entry(TexturedBatchKey key, int vertices) =>
        new() { Key = key, VertexCount = vertices, IndexCount = vertices / 2 * 3 };

    sealed class ProbeParticle : ParticleSystemBase {
        public Action Added { get; set; }
        public Action Removed { get; set; }
        public Func<float, bool> Simulation { get; set; }
        public Action<List<BatchDemandEntry>> Report { get; set; }

        public override void OnAdded() => Added?.Invoke();
        public override void OnRemoved() => Removed?.Invoke();
        public override void GetBatchDemands(List<BatchDemandEntry> demands) => Report?.Invoke(demands);
        public override bool Simulate(float dt) => Simulation?.Invoke(dt) ?? false;
        public override void Draw(Camera camera) { }
    }
}