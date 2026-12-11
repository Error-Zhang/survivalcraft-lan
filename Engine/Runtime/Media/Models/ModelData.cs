using Engine.Animation;
using Engine.Graphics;
using System.Collections.ObjectModel;

namespace Engine.Media {
    public class ModelData {
        readonly List<ModelBoneData> m_bones = [];

        readonly List<ModelMeshData> m_meshes = [];

        readonly List<ModelBuffersData> m_buffers = [];

        readonly List<ModelTextureInfo> m_textures = [];

        readonly List<ModelMaterial> m_materials = [];

        readonly List<ModelAnimation> m_animations = [];

        readonly List<ModelLightData> m_lights = [];

        readonly Dictionary<int, int> m_gltfTextureToModelIndex = [];

        readonly Dictionary<int, int> m_gltfNodeToMeshIndex = [];

        readonly Dictionary<int, int> m_gltfNodeToLightIndex = [];

        readonly ReadOnlyCollection<ModelBoneData> m_bonesView;
        readonly ReadOnlyCollection<ModelMeshData> m_meshesView;
        readonly ReadOnlyCollection<ModelBuffersData> m_buffersView;
        readonly ReadOnlyCollection<ModelTextureInfo> m_texturesView;
        readonly ReadOnlyCollection<ModelMaterial> m_materialsView;
        readonly ReadOnlyCollection<ModelAnimation> m_animationsView;
        readonly ReadOnlyCollection<ModelLightData> m_lightsView;
        readonly ReadOnlyDictionary<int, int> m_gltfTextureToModelIndexView;
        readonly ReadOnlyDictionary<int, int> m_gltfNodeToMeshIndexView;
        readonly ReadOnlyDictionary<int, int> m_gltfNodeToLightIndexView;

        public ModelData() {
            m_bonesView = m_bones.AsReadOnly();
            m_meshesView = m_meshes.AsReadOnly();
            m_buffersView = m_buffers.AsReadOnly();
            m_texturesView = m_textures.AsReadOnly();
            m_materialsView = m_materials.AsReadOnly();
            m_animationsView = m_animations.AsReadOnly();
            m_lightsView = m_lights.AsReadOnly();
            m_gltfTextureToModelIndexView = new(m_gltfTextureToModelIndex);
            m_gltfNodeToMeshIndexView = new(m_gltfNodeToMeshIndex);
            m_gltfNodeToLightIndexView = new(m_gltfNodeToLightIndex);
        }

        /// <summary>
        /// 骨骼数据。导入器通过内部可变视图填充，运行时只读访问。
        /// </summary>
        public IReadOnlyList<ModelBoneData> Bones {
            get => m_bonesView;
            init => ReplaceCollection(m_bones, value);
        }

        /// <summary>
        /// 网格数据。导入器通过内部可变视图填充，运行时只读访问。
        /// </summary>
        public IReadOnlyList<ModelMeshData> Meshes {
            get => m_meshesView;
            init => ReplaceCollection(m_meshes, value);
        }

        /// <summary>
        /// 顶点和索引缓冲数据。导入器通过内部可变视图填充，运行时只读访问。
        /// </summary>
        public IReadOnlyList<ModelBuffersData> Buffers {
            get => m_buffersView;
            init => ReplaceCollection(m_buffers, value);
        }

        /// <summary>
        /// 纹理信息列表（glTF 加载时填充，支持延迟加载）
        /// </summary>
        public IReadOnlyList<ModelTextureInfo> Textures {
            get => m_texturesView;
            init => ReplaceCollection(m_textures, value);
        }

        /// <summary>
        /// 材质数据列表（glTF 加载时填充）
        /// </summary>
        public IReadOnlyList<ModelMaterial> Materials {
            get => m_materialsView;
            init => ReplaceCollection(m_materials, value);
        }

        /// <summary>
        /// 蒙皮数据（glTF 加载时填充）
        /// </summary>
        public ModelSkin Skin { get; set; }

        /// <summary>
        /// 动画数据列表（glTF 加载时填充）
        /// </summary>
        public IReadOnlyList<ModelAnimation> Animations {
            get => m_animationsView;
            init => ReplaceCollection(m_animations, value);
        }

        /// <summary>
        /// 灯光数据列表（KHR_lights_punctual，glTF 加载时填充）
        /// </summary>
        public IReadOnlyList<ModelLightData> Lights {
            get => m_lightsView;
            init => ReplaceCollection(m_lights, value);
        }

        /// <summary>
        /// glTF 纹理 LogicalIndex 到 Textures 列表索引的映射
        /// 仅在加载过程中有效
        /// </summary>
        public IReadOnlyDictionary<int, int> GltfTextureToModelIndex {
            get => m_gltfTextureToModelIndexView;
            init => ReplaceDictionary(m_gltfTextureToModelIndex, value);
        }

        /// <summary>
        /// glTF node LogicalIndex 到 Meshes 列表索引的映射（KHR_node_visibility 用）
        /// 仅在加载过程中有效
        /// </summary>
        public IReadOnlyDictionary<int, int> GltfNodeToMeshIndex {
            get => m_gltfNodeToMeshIndexView;
            init => ReplaceDictionary(m_gltfNodeToMeshIndex, value);
        }

        /// <summary>
        /// glTF node LogicalIndex 到 Lights 列表索引的映射（KHR_node_visibility 用）
        /// 仅在加载过程中有效
        /// </summary>
        public IReadOnlyDictionary<int, int> GltfNodeToLightIndex {
            get => m_gltfNodeToLightIndexView;
            init => ReplaceDictionary(m_gltfNodeToLightIndex, value);
        }

        internal List<ModelBoneData> MutableBones => m_bones;

        internal List<ModelMeshData> MutableMeshes => m_meshes;

        internal List<ModelBuffersData> MutableBuffers => m_buffers;

        internal List<ModelTextureInfo> MutableTextures => m_textures;

        internal List<ModelMaterial> MutableMaterials => m_materials;

        internal List<ModelAnimation> MutableAnimations => m_animations;

        internal List<ModelLightData> MutableLights => m_lights;

        internal Dictionary<int, int> MutableGltfTextureToModelIndex => m_gltfTextureToModelIndex;

        internal Dictionary<int, int> MutableGltfNodeToMeshIndex => m_gltfNodeToMeshIndex;

        internal Dictionary<int, int> MutableGltfNodeToLightIndex => m_gltfNodeToLightIndex;

        /// <summary>
        /// 获取纹理在 Textures 列表中的索引
        /// </summary>
        /// <param name="gltfLogicalIndex">glTF 纹理的 LogicalIndex</param>
        /// <returns>Textures 列表中的索引，不存在返回 -1</returns>
        public int GetTextureIndex(int gltfLogicalIndex) {
            return m_gltfTextureToModelIndex.TryGetValue(gltfLogicalIndex, out int index) ? index : -1;
        }

        static void ReplaceCollection<T>(List<T> target, IReadOnlyList<T> source) {
            target.Clear();
            if (source != null) {
                target.AddRange(source);
            }
        }

        static void ReplaceDictionary<TKey, TValue>(Dictionary<TKey, TValue> target, IReadOnlyDictionary<TKey, TValue> source) {
            target.Clear();
            if (source != null) {
                foreach (KeyValuePair<TKey, TValue> pair in source) {
                    target.Add(pair.Key, pair.Value);
                }
            }
        }

        public static ModelFileFormat DetermineFileFormat(Stream stream) {
            long position = stream.Position;
            stream.Position = 0;
            byte[] header = new byte[4];
            if (stream.Read(header, 0, 4) >= 4) {
                // GLB 文件以 "glTF" 魔数开头 (0x67 0x6C 0x54 0x46)
                if (header[0] == 0x67 && header[1] == 0x6C && header[2] == 0x54 && header[3] == 0x46) {
                    stream.Position = position;
                    return ModelFileFormat.Glb;
                }
                // glTF 文本格式以 '{' 开头 (JSON 格式)
                if (header[0] == 0x7B) {
                    stream.Position = position;
                    return ModelFileFormat.Gltf;
                }
            }
            stream.Position = position;
            if (Collada.IsColladaStream(stream)) {
                return ModelFileFormat.Collada;
            }
            throw new InvalidOperationException("Unsupported model file format.");
        }

        public static ModelFileFormat DetermineFileFormat(string extension) {
            if (extension.Equals(".dae", StringComparison.OrdinalIgnoreCase)) {
                return ModelFileFormat.Collada;
            }
            if (extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase)) {
                return ModelFileFormat.Gltf;
            }
            if (extension.Equals(".glb", StringComparison.OrdinalIgnoreCase)) {
                return ModelFileFormat.Glb;
            }
            throw new InvalidOperationException("Unsupported model file format.");
        }

        public static ModelData Load(Stream stream, ModelFileFormat format) {
            return ModelFormatRegistry.Load(stream, format);
        }

        internal static ModelData LoadColladaFile(string fileName) {
            using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Read);
            return Collada.Load(stream);
        }

        public static ModelData Load(string fileName, ModelFileFormat format) {
            using (Stream stream = Storage.OpenFile(fileName, OpenFileMode.Read)) {
                return Load(stream, format);
            }
        }

        public static ModelData Load(Stream stream) {
            using PeekStream peekStream = new(stream, 256, leaveOpen: true);
            using Stream signature = peekStream.GetInitialBytesStream();
            ModelFileFormat format = DetermineFileFormat(signature);
            return Load(peekStream, format);
        }

        public static ModelData Load(string fileName) {
            using (Stream stream = Storage.OpenFile(fileName, OpenFileMode.Read)) {
                return Load(stream);
            }
        }

        public static void Save(ModelData modelData, Stream stream, ModelFileFormat format) {
            if (format == ModelFileFormat.Collada) {
                Collada.Save(modelData, stream);
                return;
            }
            throw new InvalidOperationException("Unsupported model file format.");
        }

        public static void Save(ModelData modelData, string fileName, ModelFileFormat format) {
            using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Create);
            Save(modelData, stream, format);
        }
    }
}
