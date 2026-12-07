namespace Engine.Graphics {
    public abstract class GraphicsResource : IDisposable {
        public static HashSet<GraphicsResource> m_resources = [];

        public bool m_isDisposed;

        public GraphicsResource() : this(registerForDeviceEvents: true) { }

        protected GraphicsResource(bool registerForDeviceEvents) {
            if (registerForDeviceEvents) {
                m_resources.Add(this);
            }
        }

        public virtual void Dispose() {
            m_isDisposed = true;
            m_resources.Remove(this);
        }

        public abstract int GetGpuMemoryUsage();

        public abstract void HandleDeviceLost();

        public abstract void HandleDeviceReset();

        public void VerifyNotDisposed() {
            if (m_isDisposed) {
                throw new InvalidOperationException("GraphicsResource is disposed.");
            }
        }
    }
}
