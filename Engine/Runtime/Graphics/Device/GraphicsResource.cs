namespace Engine.Graphics {
    public abstract class GraphicsResource : IDisposable {
        static readonly Lock s_resourceLock = new();
        static readonly HashSet<GraphicsResource> s_resources = [];

        public bool m_isDisposed;

        public GraphicsResource() : this(registerForDeviceEvents: true) { }

        protected GraphicsResource(bool registerForDeviceEvents) {
            if (registerForDeviceEvents) {
                lock (s_resourceLock) {
                    s_resources.Add(this);
                }
            }
        }

        public virtual void Dispose() {
            m_isDisposed = true;
            lock (s_resourceLock) {
                s_resources.Remove(this);
            }
        }

        internal static long GetTotalGpuMemoryUsage() {
            lock (s_resourceLock) {
                long total = 0;
                foreach (GraphicsResource resource in s_resources) {
                    total += resource.GetGpuMemoryUsage();
                }
                return total;
            }
        }

        internal static int Count {
            get {
                lock (s_resourceLock) {
                    return s_resources.Count;
                }
            }
        }

        public static int ResourceCount => Count;

        internal static IReadOnlyCollection<GraphicsResource> RegisteredResources => Snapshot();

        internal static void Register(GraphicsResource resource) {
            ArgumentNullException.ThrowIfNull(resource);
            lock (s_resourceLock) {
                s_resources.Add(resource);
            }
        }

        internal static void HandleDeviceLostForAll() {
            foreach (GraphicsResource resource in Snapshot()) {
                resource.HandleDeviceLost();
            }
        }

        internal static void HandleDeviceResetForAll() {
            foreach (GraphicsResource resource in Snapshot()) {
                resource.HandleDeviceReset();
            }
        }

        internal static void ForEach(Action<GraphicsResource> action) {
            ArgumentNullException.ThrowIfNull(action);
            foreach (GraphicsResource resource in Snapshot()) {
                action(resource);
            }
        }

        static GraphicsResource[] Snapshot() {
            lock (s_resourceLock) {
                return s_resources.ToArray();
            }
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
