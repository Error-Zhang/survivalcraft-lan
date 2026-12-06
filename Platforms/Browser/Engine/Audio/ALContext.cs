namespace Engine.Browser {
    public class ALContext : IDisposable {
        public static IntPtr m_device;
        public static IntPtr m_context;

        internal bool IsReady { get; private set; }

        public unsafe ALContext() {
            m_device = OAL.alcOpenDevice(null);
            if (m_device == IntPtr.Zero) {
                Log.Error("Could not create audio device");
                return;
            }
            try {
                m_context = OAL.alcCreateContext(m_device, null);
                IsReady = m_context != IntPtr.Zero && OAL.alcMakeContextCurrent(m_context);
                if (!IsReady) {
                    Log.Error("Could not activate audio context");
                }
            }
            catch {
                Dispose();
                throw;
            }
        }

        public void Dispose() {
            if (m_context != IntPtr.Zero) {
                if (IsReady) {
                    OAL.alcMakeContextCurrent(IntPtr.Zero);
                    IsReady = false;
                }
                OAL.alcDestroyContext(m_context);
                m_context = IntPtr.Zero;
            }
            if (m_device != IntPtr.Zero) {
                OAL.alcCloseDevice(m_device);
                m_device = IntPtr.Zero;
            }
        }
    }
}
