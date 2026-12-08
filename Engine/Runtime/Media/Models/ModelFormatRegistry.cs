namespace Engine.Media;

/// <summary>
/// 统一管理模型格式加载器。
/// 共享模型数据只依赖这个门面，具体格式加载器可以在后续拆到独立程序集。
/// </summary>
public static class ModelFormatRegistry {
    public delegate ModelData StreamLoader(Stream stream, string basePath);

    static readonly object s_sync = new();
    static readonly Dictionary<ModelFileFormat, StreamLoader> s_streamLoaders = [];
    static readonly Dictionary<ModelFileFormat, Func<string, ModelData>> s_fileLoaders = [];

    static ModelFormatRegistry() {
        Register(ModelFileFormat.Collada,
            static (stream, _) => Collada.Load(stream),
            static fileName => ModelData.LoadColladaFile(fileName));
        Register(ModelFileFormat.Gltf,
            static (stream, basePath) => GltfLoader.Load(stream, basePath),
            static fileName => GltfLoader.LoadFromFile(fileName));
        Register(ModelFileFormat.Glb,
            static (stream, basePath) => GltfLoader.Load(stream, basePath),
            static fileName => GltfLoader.LoadFromFile(fileName));
    }

    /// <summary>
    /// 内容系统使用的外部资源解析回调。保留原有 GltfLoader 回调的行为。
    /// </summary>
    public static Func<string, Stream> ExternalStreamResolver {
        get => GltfLoader.LoadExternalStreamCallback;
        set => GltfLoader.LoadExternalStreamCallback = value;
    }

    public static void Register(ModelFileFormat format, StreamLoader streamLoader, Func<string, ModelData> fileLoader = null) {
        ArgumentNullException.ThrowIfNull(streamLoader);
        lock (s_sync) {
            s_streamLoaders[format] = streamLoader;
            if (fileLoader != null) {
                s_fileLoaders[format] = fileLoader;
            }
            else {
                s_fileLoaders.Remove(format);
            }
        }
    }

    public static bool IsRegistered(ModelFileFormat format) {
        lock (s_sync) {
            return s_streamLoaders.ContainsKey(format);
        }
    }

    public static bool IsGltfFile(string filePath) {
        string extension = Storage.GetExtension(filePath);
        return extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".glb", StringComparison.OrdinalIgnoreCase);
    }

    public static ModelData Load(Stream stream, ModelFileFormat format, string basePath = null) {
        ArgumentNullException.ThrowIfNull(stream);
        StreamLoader loader;
        lock (s_sync) {
            s_streamLoaders.TryGetValue(format, out loader);
        }
        return loader != null
            ? loader(stream, basePath)
            : throw new InvalidOperationException($"模型格式 {format} 尚未注册加载器。");
    }

    public static ModelData LoadFile(string fileName, ModelFileFormat format) {
        ArgumentNullException.ThrowIfNull(fileName);
        Func<string, ModelData> loader;
        lock (s_sync) {
            s_fileLoaders.TryGetValue(format, out loader);
        }
        return loader != null
            ? loader(fileName)
            : throw new InvalidOperationException($"模型格式 {format} 尚未注册文件加载器。");
    }

    public static ModelData LoadFile(string fileName) {
        ModelFileFormat format = ModelData.DetermineFileFormat(Storage.GetExtension(fileName));
        return LoadFile(fileName, format);
    }
}
