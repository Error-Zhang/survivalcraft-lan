namespace Engine.Graphics {
    public abstract class BaseBatch {
        public int Layer { get; init; }
        internal int CreationOrder { get; set; }

        public DepthStencilState DepthStencilState { get; set; }

        public RasterizerState RasterizerState { get; set; }

        public BlendState BlendState { get; set; }

        public abstract bool IsEmpty();

        public abstract void Clear();

        public abstract void Flush(Matrix matrix, Vector4 color, bool clearAfterFlush = true);

        protected static void AppendIndices(DynamicArray<int> destination, DynamicArray<int> source, int vertexOffset) {
            int sourceCount = source.Count;
            int start = destination.Count;
            destination.Count = checked(start + sourceCount);
            int[] sourceArray = source.Array;
            int[] destinationArray = destination.Array;
            for (int i = 0; i < sourceCount; i++) {
                destinationArray[start + i] = sourceArray[i] + vertexOffset;
            }
        }
    }
}
