using GameEntitySystem;

namespace Game {
    public partial class SubsystemModelsRenderer {
        readonly Dictionary<ComponentModel, ModelData> m_componentModels = new(ReferenceEqualityComparer.Instance);
        readonly List<ModelData> m_registeredModels = [];
        readonly List<ModelData> m_visibleModels = [];
        readonly List<(ModelData Model, int PrepareOrder)> m_lastSortInput = [];
        readonly List<ModelData> m_sortedModels = [];
        readonly List<ModelData> m_customModelsToDraw = [];
        readonly List<ModelData>[] m_modelsToDraw = [[], [], [], []];
        bool m_registrationSnapshotDirty;
        bool m_preparingView;

        public override void OnEntityAdded(Entity entity) {
            foreach (ComponentModel component in entity.FindComponents<ComponentModel>()) {
                m_componentModels.Add(component, new ModelData {
                    ComponentModel = component,
                    ComponentBody = entity.FindComponent<ComponentBody>(),
                    Light = m_subsystemSky.SkyLightIntensity,
                    IsRegistered = true
                });
                m_registrationSnapshotDirty = true;
            }
        }

        public override void OnEntityRemoved(Entity entity) {
            foreach (ComponentModel component in entity.FindComponents<ComponentModel>()) {
                if (m_componentModels.Remove(component, out ModelData model)) {
                    model.IsRegistered = false;
                    m_registrationSnapshotDirty = true;
                }
            }
        }

        internal void PrepareModelsForView(Camera camera) {
            if (m_preparingView) {
                return;
            }
            m_preparingView = true;
            try {
                bool skipped = false;
                ModsManager.HookAction("PrepareModels", loader => {
                    loader.PrepareModels(this, camera, skipped, out bool skip);
                    skipped |= skip;
                    return false;
                });
                if (skipped) {
                    return;
                }

                ModelsDrawn = 0;
                foreach (List<ModelData> pass in m_modelsToDraw) {
                    pass.Clear();
                }
                m_customModelsToDraw.Clear();
                CollectVisibleModels(camera);
                SortVisibleModels();

                ICustomModelRenderer customRenderer = UseCustomRendering ? CustomRenderer : null;
                foreach (ModelData model in m_sortedModels) {
                    if (!CanPrepare(model)) {
                        continue;
                    }
                    PrepareModel(model, camera);
                    if (!CanPrepare(model)) {
                        continue;
                    }
                    if (customRenderer != null) {
                        m_customModelsToDraw.Add(model);
                    }
                    else {
                        m_modelsToDraw[(int)model.ComponentModel.RenderingMode].Add(model);
                    }
                }

                if (customRenderer != null) {
                    m_customModelsToDraw.RemoveAll(static model => !CanPrepare(model));
                    customRenderer.BeginFrame(camera, m_customModelsToDraw);
                    ModelsDrawn += m_customModelsToDraw.Count;
                }
                else if (m_registrationSnapshotDirty) {
                    foreach (List<ModelData> pass in m_modelsToDraw) {
                        pass.RemoveAll(static model => !CanPrepare(model));
                    }
                }
            }
            finally {
                m_preparingView = false;
            }
        }

        void CollectVisibleModels(Camera camera) {
            if (m_registrationSnapshotDirty) {
                m_registeredModels.Clear();
                m_registeredModels.AddRange(m_componentModels.Values);
                m_registrationSnapshotDirty = false;
            }

            // 可见性回调可能增删实体。新增登记从下个视图开始，已移除的登记立即失效。
            m_visibleModels.Clear();
            foreach (ModelData model in m_registeredModels) {
                if (!CanPrepare(model)) {
                    continue;
                }
                ComponentModel component = model.ComponentModel;
                component.CalculateIsVisible(camera);
                if (component.IsVisibleForCamera && CanPrepare(model)) {
                    m_visibleModels.Add(model);
                }
            }
        }

        void SortVisibleModels() {
            if (SortInputMatches()) {
                return;
            }

            // 保留原排序器对同一批候选与同序号的输出。视图仍独立计算可见性。
            m_lastSortInput.Clear();
            foreach (ModelData model in m_visibleModels) {
                m_lastSortInput.Add((model, model.ComponentModel.PrepareOrder));
            }
            m_sortedModels.Clear();
            m_sortedModels.AddRange(m_visibleModels);
            m_sortedModels.Sort();
        }

        bool SortInputMatches() {
            if (m_lastSortInput.Count != m_visibleModels.Count) {
                return false;
            }
            for (int i = 0; i < m_visibleModels.Count; i++) {
                ModelData model = m_visibleModels[i];
                (ModelData previousModel, int previousOrder) = m_lastSortInput[i];
                if (!ReferenceEquals(model, previousModel) || model.ComponentModel.PrepareOrder != previousOrder) {
                    return false;
                }
            }
            return true;
        }

        static bool CanPrepare(ModelData model) => model.IsRegistered && model.ComponentModel.Model != null;
    }
}