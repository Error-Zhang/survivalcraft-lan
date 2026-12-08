namespace Engine.Media;

/// <summary>
/// 客户端 GLTF 格式注册器。
/// 该程序集承载 SharpGLTF，服务端不需要引用它。
/// </summary>
public static class GltfModelFormatRegistration {
    static int s_registered;

    public static void Register() {
        if (Interlocked.Exchange(ref s_registered, 1) != 0) {
            return;
        }

        ModelFormatRegistry.Register(
            ModelFileFormat.Gltf,
            static (stream, basePath) => GltfLoader.Load(stream, basePath),
            static fileName => GltfLoader.LoadFromFile(fileName));
        ModelFormatRegistry.Register(
            ModelFileFormat.Glb,
            static (stream, basePath) => GltfLoader.Load(stream, basePath),
            static fileName => GltfLoader.LoadFromFile(fileName));
    }
}
