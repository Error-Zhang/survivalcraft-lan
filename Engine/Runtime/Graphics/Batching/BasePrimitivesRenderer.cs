using Engine.Media;

namespace Engine.Graphics {
    public class BasePrimitivesRenderer<T1, T2, T3> where T1 : BaseFlatBatch, new()
        where T2 : BaseTexturedBatch, new()
        where T3 : BaseFontBatch, new() {
        bool m_sortNeeded;

        readonly List<BaseBatch> m_allBatches = [];

        public LinkedList<T1> m_flatBatches = new();

        public LinkedList<T2> m_texturedBatches = new();

        public LinkedList<T3> m_fontBatches = new();

        public IEnumerable<T1> FlatBatches => m_flatBatches;

        public IEnumerable<T2> TexturedBatches => m_texturedBatches;

        public IEnumerable<T3> FontBatches => m_fontBatches;

        public T1 FindFlatBatch(int layer, DepthStencilState depthStencilState, RasterizerState rasterizerState, BlendState blendState) {
            for (LinkedListNode<T1> linkedListNode = m_flatBatches.First; linkedListNode != null; linkedListNode = linkedListNode.Next) {
                T1 value = linkedListNode.Value;
                if (layer == value.Layer
                    && depthStencilState == value.DepthStencilState
                    && rasterizerState == value.RasterizerState
                    && blendState == value.BlendState) {
                    if (linkedListNode.Previous != null) {
                        m_flatBatches.Remove(linkedListNode);
                        m_flatBatches.AddFirst(linkedListNode);
                    }
                    return value;
                }
            }
            T1 val = new() { Layer = layer, DepthStencilState = depthStencilState, RasterizerState = rasterizerState, BlendState = blendState };
            m_flatBatches.AddFirst(val);
            AddBatch(val);
            return val;
        }

        public T2 FindTexturedBatch(Texture2D texture,
            bool useAlphaTest,
            int layer,
            DepthStencilState depthStencilState,
            RasterizerState rasterizerState,
            BlendState blendState,
            SamplerState samplerState) {
            ArgumentNullException.ThrowIfNull(texture);
            for (LinkedListNode<T2> linkedListNode = m_texturedBatches.First; linkedListNode != null; linkedListNode = linkedListNode.Next) {
                T2 value = linkedListNode.Value;
                if (texture == value.Texture
                    && useAlphaTest == value.UseAlphaTest
                    && layer == value.Layer
                    && depthStencilState == value.DepthStencilState
                    && rasterizerState == value.RasterizerState
                    && blendState == value.BlendState
                    && samplerState == value.SamplerState) {
                    if (linkedListNode.Previous != null) {
                        m_texturedBatches.Remove(linkedListNode);
                        m_texturedBatches.AddFirst(linkedListNode);
                    }
                    return value;
                }
            }
            T2 val = new() {
                Layer = layer,
                UseAlphaTest = useAlphaTest,
                Texture = texture,
                SamplerState = samplerState,
                DepthStencilState = depthStencilState,
                RasterizerState = rasterizerState,
                BlendState = blendState
            };
            m_texturedBatches.AddFirst(val);
            AddBatch(val);
            return val;
        }

        public T3 FindFontBatch(BitmapFont font,
            int layer,
            DepthStencilState depthStencilState,
            RasterizerState rasterizerState,
            BlendState blendState,
            SamplerState samplerState) {
            ArgumentNullException.ThrowIfNull(font);
            for (LinkedListNode<T3> linkedListNode = m_fontBatches.First; linkedListNode != null; linkedListNode = linkedListNode.Next) {
                T3 value = linkedListNode.Value;
                if (font == value.Font
                    && layer == value.Layer
                    && depthStencilState == value.DepthStencilState
                    && rasterizerState == value.RasterizerState
                    && blendState == value.BlendState
                    && samplerState == value.SamplerState) {
                    if (linkedListNode.Previous != null) {
                        m_fontBatches.Remove(linkedListNode);
                        m_fontBatches.AddFirst(linkedListNode);
                    }
                    return value;
                }
            }
            T3 val = new() {
                Layer = layer,
                Font = font,
                SamplerState = samplerState,
                DepthStencilState = depthStencilState,
                RasterizerState = rasterizerState,
                BlendState = blendState
            };
            m_fontBatches.AddFirst(val);
            AddBatch(val);
            return val;
        }

        public void Flush(Matrix matrix, bool clearAfterFlush = true, int maxLayer = int.MaxValue) {
            Flush(matrix, Vector4.One, clearAfterFlush, maxLayer);
        }

        public void Flush(Matrix matrix, Vector4 color, bool clearAfterFlush = true, int maxLayer = int.MaxValue) {
            IReadOnlyList<BaseBatch> batches = GetBatchesInDrawOrder();
            for (int i = 0; i < batches.Count; i++) {
                BaseBatch batch = batches[i];
                if (batch.Layer > maxLayer) {
                    break;
                }
                if (!batch.IsEmpty()) {
                    batch.Flush(matrix, color, clearAfterFlush);
                }
            }
        }

        protected void AddBatch(BaseBatch batch) {
            m_sortNeeded |= m_allBatches.Count > 0 && m_allBatches[^1].Layer > batch.Layer;
            batch.CreationOrder = m_allBatches.Count;
            m_allBatches.Add(batch);
        }

        public IReadOnlyList<BaseBatch> GetBatchesInDrawOrder() {
            if (m_sortNeeded) {
                // 同层保留批的创建顺序，避免插入其他层时改变透明混合结果。
                m_allBatches.Sort(static (first, second) => {
                    int layerOrder = first.Layer.CompareTo(second.Layer);
                    return layerOrder != 0 ? layerOrder : first.CreationOrder.CompareTo(second.CreationOrder);
                });
                m_sortNeeded = false;
            }
            return m_allBatches;
        }

        public void Clear() {
            foreach (BaseBatch allBatch in m_allBatches) {
                allBatch.Clear();
            }
        }
    }
}
