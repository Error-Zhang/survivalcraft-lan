using System.Runtime.ExceptionServices;

namespace Game {
    public partial class SubsystemModelsRenderer {
        ModelShader m_shaderOpaque;
        ModelShader m_shaderAlphaTested;
        ModelShader m_shaderSkinnedOpaque;
        ModelShader m_shaderSkinnedAlphaTested;
        bool m_disposed;

        // 模组提供的着色器只借给当前世界，由提供方负责释放。
        public ModelShader ShaderOpaque { get; set; }
        public ModelShader ShaderAlphaTested { get; set; }
        public ModelShader ShaderSkinnedOpaque { get; set; }
        public ModelShader ShaderSkinnedAlphaTested { get; set; }

        internal void InitializeDefaultShaders(Func<bool, int, int, ModelShader> createShader, int jointLimit) {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            if (m_shaderOpaque != null) {
                throw new InvalidOperationException("此世界的默认模型着色器已经初始化。");
            }

            try {
                m_shaderOpaque = createShader(false, MaxInstancesCount, 0);
                m_shaderAlphaTested = createShader(true, MaxInstancesCount, 0);
                // 蒙皮模型逐个绘制，将剩余 uniform 留给骨骼矩阵。
                m_shaderSkinnedOpaque = createShader(false, 1, jointLimit);
                m_shaderSkinnedAlphaTested = createShader(true, 1, jointLimit);
            }
            catch (Exception creationError) {
                List<Exception> errors = ReleaseDefaultShaders();
                if (errors != null) {
                    errors.Insert(0, creationError);
                    throw new AggregateException(errors);
                }
                throw;
            }
        }

        public override void Dispose() {
            if (m_disposed) {
                return;
            }
            m_disposed = true;
            ShaderOpaque = null;
            ShaderAlphaTested = null;
            ShaderSkinnedOpaque = null;
            ShaderSkinnedAlphaTested = null;
            List<Exception> errors = ReleaseDefaultShaders();
            if (errors is [Exception error]) {
                ExceptionDispatchInfo.Throw(error);
            }
            if (errors != null) {
                throw new AggregateException(errors);
            }
        }

        List<Exception> ReleaseDefaultShaders() {
            List<Exception> errors = null;
            Release(ref m_shaderSkinnedAlphaTested);
            Release(ref m_shaderSkinnedOpaque);
            Release(ref m_shaderAlphaTested);
            Release(ref m_shaderOpaque);
            return errors;

            void Release(ref ModelShader shader) {
                ModelShader owned = shader;
                shader = null;
                try {
                    owned?.Dispose();
                }
                catch (Exception error) {
                    (errors ??= []).Add(error);
                }
            }
        }
    }
}