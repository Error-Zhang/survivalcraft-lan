using Engine.Graphics;
using Engine.Media;

namespace Game.IContentReader {
    public class DaeModelReader : IContentReader {
        public override string Type => "Engine.Graphics.Model";
        // 因为 ContentManager.ReaderList 的键是上面的 Type，所以 gltf、glb 也通过此 Reader 读取
        public override string[] DefaultSuffix => ["gltf", "glb", "dae"];

        public override object Get(ContentInfo[] contents) {
            var content = contents[0];
            if (content == null) {
                return null;
            }
            ModelData data = ReadModelData(content);
            return GameRuntimeServices.IsHeadless ? Model.LoadCpu(data) : Model.Load(data, keepSourceVertexDataInTags: true);
        }

        internal static ModelData ReadModelData(ContentInfo content) {
            using Stream stream = content.OpenRead();
            return ModelFormatRegistry.IsGltfFile(content.ContentSuffix)
                ? ModelFormatRegistry.Load(stream,
                    content.ContentSuffix.Equals(".glb", StringComparison.OrdinalIgnoreCase)
                        ? ModelFileFormat.Glb
                        : ModelFileFormat.Gltf,
                    Path.GetDirectoryName(content.AbsolutePath))
                : ModelData.Load(stream);
        }
    }
}
