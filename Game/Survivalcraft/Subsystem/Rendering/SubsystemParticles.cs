using Engine;
using Engine.Graphics;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Particles")]
    public class SubsystemParticles : Subsystem, IDrawable, IUpdateable {
        public SubsystemTime m_subsystemTime;

        readonly record struct Registration(ParticleSystemBase System, long Sequence, bool Ready = false, List<BatchDemandEntry> Demands = null);

        readonly Dictionary<ParticleSystemBase, Registration> m_particleSystems = new(ReferenceEqualityComparer.Instance);
        readonly Dictionary<TexturedBatchKey, (int VertexCount, int IndexCount)> m_batchDemand = [];
        readonly Stack<List<BatchDemandEntry>> m_spareDemands = [];
        readonly List<Registration> m_frameSnapshot = [];
        readonly List<Registration> m_endedParticleSystems = [];
        long m_registrationSequence;
        bool m_frameSnapshotDirty;
        bool m_processingFrame;
        bool m_disposed;

        public PrimitivesRenderer3D PrimitivesRenderer = new();

        public bool ParticleSystemsDraw = true;

        public bool ParticleSystemsSimulate = true;

        public int[] m_drawOrders = [300];

        public IReadOnlyCollection<ParticleSystemBase> ParticleSystems => m_particleSystems.Keys;
        internal IReadOnlyDictionary<TexturedBatchKey, (int VertexCount, int IndexCount)> BatchDemand => m_batchDemand;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public SubsystemSky SubsystemSky { get; private set; }

        public int[] DrawOrders => m_drawOrders;

        public void AddParticleSystem(ParticleSystemBase particleSystem, bool throwOnAlreadyAdded = false) {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            if (particleSystem.SubsystemParticles != null) {
                if (throwOnAlreadyAdded) {
                    throw new InvalidOperationException("Particle system is already added.");
                }
                return;
            }

            Registration registration = new(particleSystem, ++m_registrationSequence);
            m_particleSystems.Add(particleSystem, registration);
            particleSystem.SubsystemParticles = this;
            particleSystem.RegistrationSequence = registration.Sequence;
            InvalidateFrameSnapshot();
            List<BatchDemandEntry> demands = null;
            try {
                particleSystem.OnAdded();
                if (!IsCurrent(registration)) {
                    return;
                }
                if (!m_spareDemands.TryPop(out demands)) {
                    demands = [];
                }
                particleSystem.GetBatchDemands(demands);
                if (!IsCurrent(registration)) {
                    return;
                }
                demands.RemoveAll(static entry => entry.Key == null || entry.VertexCount <= 0 || entry.IndexCount <= 0);
                if (demands.Count != 0) {
                    // 只撤回当次登记时记录的容量，回调可以改变后续报告。
                    AdjustBatchDemand(demands, 1);
                    m_particleSystems[particleSystem] = registration with { Ready = true, Demands = demands };
                    demands = null;
                }
                else {
                    m_particleSystems[particleSystem] = registration with { Ready = true };
                }
                InvalidateFrameSnapshot();
            }
            catch {
                if (IsCurrent(registration)) {
                    Detach(particleSystem);
                }
                throw;
            }
            finally {
                if (demands != null) {
                    RecycleDemands(demands);
                }
            }
            ModsManager.HookAction("OnNetworkParticleSystemAdded", loader => loader.OnNetworkParticleSystemAdded(particleSystem));
        }

        public void RemoveParticleSystem(ParticleSystemBase particleSystem, bool throwOnNotFound = false) {
            if (Detach(particleSystem)) {
                particleSystem.OnRemoved();
                return;
            }
            if (throwOnNotFound) {
                throw new InvalidOperationException("Particle system is not added.");
            }
        }

        bool IsCurrent(Registration registration) =>
            registration.System.SubsystemParticles == this && registration.System.RegistrationSequence == registration.Sequence;

        bool Detach(ParticleSystemBase particleSystem) {
            if (!m_particleSystems.Remove(particleSystem, out Registration registration)) {
                return false;
            }
            particleSystem.SubsystemParticles = null;
            particleSystem.ClearRenderBatches();
            InvalidateFrameSnapshot();
            if (registration.Demands != null) {
                AdjustBatchDemand(registration.Demands, -1);
                RecycleDemands(registration.Demands);
            }
            return true;
        }

        void RecycleDemands(List<BatchDemandEntry> demands) {
            demands.Clear();
            if (!m_disposed) {
                m_spareDemands.Push(demands);
            }
        }

        void AdjustBatchDemand(List<BatchDemandEntry> demands, int sign) {
            foreach (BatchDemandEntry entry in demands) {
                TexturedBatchKey key = entry.Key;
                int vertexCount = m_batchDemand.TryGetValue(key, out (int VertexCount, int IndexCount) value) ? value.VertexCount : 0;
                int indexCount = value.IndexCount;
                vertexCount += sign * entry.VertexCount;
                indexCount += sign * entry.IndexCount;
                if (vertexCount <= 0 && indexCount <= 0) {
                    m_batchDemand.Remove(key);
                }
                else {
                    m_batchDemand[key] = (vertexCount, indexCount);
                }
            }
        }

        public bool ContainsParticleSystem(ParticleSystemBase particleSystem) => particleSystem.SubsystemParticles == this;

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            SubsystemSky = Project.FindSubsystem<SubsystemSky>(true);
        }

        public virtual void Update(float dt) {
            if (!ParticleSystemsSimulate || !TryBeginFrame()) {
                return;
            }
            try {
                float gameTimeDelta = m_subsystemTime.GameTimeDelta;
                foreach (Registration registration in m_frameSnapshot) {
                    if (!registration.Ready || !IsCurrent(registration)) {
                        continue;
                    }
                    try {
                        if (registration.System.Simulate(gameTimeDelta)) {
                            m_endedParticleSystems.Add(registration);
                        }
                    }
                    catch (Exception e) {
                        Log.Error(e);
                        m_endedParticleSystems.Add(registration);
                    }
                }
                foreach (Registration ended in m_endedParticleSystems) {
                    RemoveIfCurrent(ended);
                }
            }
            finally {
                m_endedParticleSystems.Clear();
                EndFrame();
            }
        }

        public virtual void Draw(Camera camera, int drawOrder) {
            if (!ParticleSystemsDraw || !TryBeginFrame()) {
                return;
            }
            try {
                // 按账本（粒子系统增删时自报容量的累计）一次性精确预扩容共享批次：
                // 消除逐 quad/逐系统扩容爬坡（DynamicArray 精确扩容下大批量入队是 O(N²) 拷贝）
                foreach (KeyValuePair<TexturedBatchKey, (int VertexCount, int IndexCount)> entry in m_batchDemand) {
                    PrimitivesRenderer.TexturedBatch(
                        entry.Key.Texture,
                        entry.Key.UseAlphaTest,
                        entry.Key.Layer,
                        entry.Key.DepthStencilState,
                        entry.Key.RasterizerState,
                        entry.Key.BlendState,
                        entry.Key.SamplerState
                    ).EnsureCapacity(entry.Value.VertexCount, entry.Value.IndexCount);
                }
                foreach (Registration registration in m_frameSnapshot) {
                    if (!registration.Ready || !IsCurrent(registration)) {
                        continue;
                    }
                    try {
                        registration.System.Draw(camera);
                    }
                    catch (Exception e) {
                        Log.Error(e);
                    }
                }
                if (m_disposed) {
                    return;
                }
                Shader shader = ContentManager.Get<Shader>("Shaders/AlphaTested");
                shader.GetParameter("u_origin").SetValue(Vector2.Zero);
                shader.GetParameter("u_viewProjectionMatrix").SetValue(camera.ViewProjectionMatrix);
                shader.GetParameter("u_viewPosition").SetValue(camera.ViewPosition);
                shader.GetParameter("u_fogYMultiplier").SetValue(SubsystemSky.VisibilityRangeYMultiplier);
                shader.GetParameter("u_fogColor").SetValue(new Vector3(SubsystemSky.ViewFogColor));
                shader.GetParameter("u_hazeStartDensity").SetValue(new Vector2(SubsystemSky.ViewHazeStart, SubsystemSky.ViewHazeDensity));
                shader.GetParameter("u_fogBottomTopDensity")
                    .SetValue(new Vector3(SubsystemSky.ViewFogBottom, SubsystemSky.ViewFogTop, SubsystemSky.ViewFogDensity));
                shader.GetParameter("u_alphaThreshold").SetValue(0f);
                ShaderParameter parameter = shader.GetParameter("u_texture");
                ShaderParameter parameter2 = shader.GetParameter("u_samplerState");
                foreach (TexturedBatch3D texturedBatch in PrimitivesRenderer.TexturedBatches) {
                    Display.DepthStencilState = texturedBatch.DepthStencilState;
                    Display.RasterizerState = texturedBatch.RasterizerState;
                    Display.BlendState = texturedBatch.BlendState;
                    parameter.SetValue(texturedBatch.Texture);
                    parameter2.SetValue(texturedBatch.SamplerState);
                    texturedBatch.FlushWithDeviceState(shader);
                }
                PrimitivesRenderer.Flush(camera.ViewProjectionMatrix);
            }
            finally {
                EndFrame();
            }
        }

        bool TryBeginFrame() {
            if (m_processingFrame || m_disposed) {
                return false;
            }
            if (m_frameSnapshotDirty) {
                // 登记未变时复用快照，回调新增的系统从下次遍历开始生效。
                m_frameSnapshot.AddRange(m_particleSystems.Values);
                m_frameSnapshotDirty = false;
            }
            m_processingFrame = true;
            return true;
        }

        void EndFrame() {
            m_processingFrame = false;
            if (m_frameSnapshotDirty) {
                m_frameSnapshot.Clear();
            }
        }

        void InvalidateFrameSnapshot() {
            m_frameSnapshotDirty = true;
            if (!m_processingFrame) {
                m_frameSnapshot.Clear();
            }
        }

        void RemoveIfCurrent(Registration registration) {
            if (IsCurrent(registration)) {
                try {
                    RemoveParticleSystem(registration.System);
                }
                catch (Exception error) {
                    Log.Error(error);
                }
            }
        }

        public override void Dispose() {
            if (m_disposed) {
                return;
            }
            m_disposed = true;
            foreach (Registration registration in m_particleSystems.Values.ToArray()) {
                RemoveIfCurrent(registration);
            }
            m_spareDemands.Clear();
            PrimitivesRenderer.Clear();
        }
    }
}
