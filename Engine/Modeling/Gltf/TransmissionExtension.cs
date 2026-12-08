
namespace Engine.Media {
    /// <summary>
    /// KHR_materials_transmission 扩展
    /// 支持折射透射效果（玻璃、水）
    /// </summary>
    public class TransmissionExtension : MaterialExtension {
        public override string ExtensionName => "KHR_materials_transmission";

        /// <summary>
        /// 透射因子（0-1）
        /// </summary>
        public float Factor { get; set; }

        /// <summary>
        /// 透射纹理
        /// </summary>
        public ModelMaterialTexture Texture { get; set; }

        public override bool IsEnabled => Factor > 0;

        public override IEnumerable<MaterialTextureSlot> GetTextureSlots() {
            if (Texture != null) {
                yield return MaterialTextureSlot.Transmission;
            }
        }

        public override void LoadFromSource(object material, ModelData modelData) {
            dynamic gltfMaterial = material;
            dynamic channel = gltfMaterial.FindChannel("Transmission");
            if (channel != null) {
                Factor = GltfMaterialExtensionHelpers.GetChannelFactor(channel, "TransmissionFactor", 0f);
                Texture = GltfMaterialExtensionHelpers.LoadTextureFromChannel(modelData, channel);
            }
        }

        public override void AppendDefines(IShaderDefineBuilder defines) {
            if (IsEnabled) {
                defines.AddMaterialExtension("TRANSMISSION");
                if (Texture != null) {
                    defines.AddTextureMap("TRANSMISSION");
                    if (Texture.HasUVTransform) {
                        defines.AddUVTransform("TRANSMISSION");
                    }
                }
            }
        }
    }
}
