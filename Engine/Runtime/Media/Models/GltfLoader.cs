using SharpGLTF.Schema2;
using SharpGLTF.Validation;
using BYTES = System.ArraySegment<byte>;

namespace Engine.Media {
    public static class GltfLoader {
        // 内容仓库保留流所有权，加载器读取回调返回的资源。
        public static Func<string, Stream> LoadExternalStreamCallback { get; set; }

        public static bool IsGltfFile(string filePath) {
            string extension = Storage.GetExtension(filePath);
            return extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".glb", StringComparison.OrdinalIgnoreCase);
        }

        public static ModelData LoadFromFile(string filePath) {
            ArgumentNullException.ThrowIfNull(filePath);
            // 由库的文件加载入口解析相对资源，文件加载不依赖内容仓库。
            ModelRoot root = ModelRoot.Load(filePath, new ReadSettings { Validation = ValidationMode.Skip });
            return ConvertToModelData(root);
        }

        public static ModelData Load(Stream stream, string basePath = null) {
            ArgumentNullException.ThrowIfNull(stream);
            Func<string, Stream> loadResource = LoadExternalStreamCallback;
            string resourceDirectory = basePath?.Replace('\\', '/');
            ReadContext context = ReadContext.Create(ReadResource);
            context.Validation = ValidationMode.Skip;
            if (stream.CanSeek) {
                return ConvertToModelData(context.ReadSchema2(stream));
            }

            using MemoryStream buffered = new();
            stream.CopyTo(buffered);
            buffered.Position = 0;
            return ConvertToModelData(context.ReadSchema2(buffered));

            BYTES ReadResource(string assetName) {
                string assetPath = Uri.UnescapeDataString(assetName);
                string path = resourceDirectory == null ? assetPath : Storage.CombinePaths(resourceDirectory, assetPath);
                Stream resource = loadResource?.Invoke(path) ?? throw new FileNotFoundException($"Missing glTF resource: {path}", path);
                if (!resource.CanSeek) {
                    using MemoryStream copy = new();
                    resource.CopyTo(copy);
                    return new BYTES(copy.GetBuffer(), 0, checked((int)copy.Length));
                }

                long start = resource.Position;
                try {
                    int length = checked((int)(resource.Length - start));
                    byte[] bytes = GC.AllocateUninitializedArray<byte>(length);
                    resource.ReadExactly(bytes);
                    return new BYTES(bytes);
                }
                finally {
                    resource.Position = start;
                }
            }
        }
        static ModelData ConvertToModelData(ModelRoot modelRoot) {
            ModelData modelData = new();

            // 构建节点名称到索引的映射
            Dictionary<Node, int> nodeToIndex = new();
            List<Node> allNodes = new();

            // 首先收集所有节点
            foreach (Node node in modelRoot.LogicalNodes) {
                nodeToIndex[node] = allNodes.Count;
                allNodes.Add(node);
            }

            // 加载纹理和材质（在网格之前，因为需要建立索引映射）
            Dictionary<Texture, int> textureToIndex = new();
            Dictionary<Material, int> materialToIndex = new();
            GltfMaterialConverter.ConvertTexturesAndMaterials(modelRoot, modelData, textureToIndex, materialToIndex);

            // 转换骨骼/节点数据
            GltfBoneConverter.ConvertBones(modelRoot, modelData, allNodes, nodeToIndex);

            // 转换网格数据
            GltfMeshConverter.ConvertMeshes(modelRoot, modelData, allNodes, nodeToIndex, textureToIndex, materialToIndex);

            // 转换蒙皮数据
            GltfBoneConverter.ConvertSkins(modelRoot, modelData, nodeToIndex);

            // 转换动画数据
            GltfAnimationConverter.ConvertAnimations(modelRoot, modelData);
            return modelData;
        }
    }
}