
namespace Engine.Media {
    /// <summary>
    /// KHR_materials_iridescence 扩展
    /// </summary>
    public class IridescenceExtension : MaterialExtension {
        public override string ExtensionName => "KHR_materials_iridescence";

        public float Factor { get; set; }
        public float IOR { get; set; } = 1.3f;
        public float ThicknessMinimum { get; set; } = 100f;
        public float ThicknessMaximum { get; set; } = 400f;
        public ModelMaterialTexture Texture { get; set; }
        public ModelMaterialTexture ThicknessTexture { get; set; }

        public override bool IsEnabled => Factor > 0f;

        public override IEnumerable<MaterialTextureSlot> GetTextureSlots() {
            if (Texture != null) {
                yield return MaterialTextureSlot.Iridescence;
            }
            if (ThicknessTexture != null) {
                yield return MaterialTextureSlot.IridescenceThickness;
            }
        }

        public override void LoadFromSource(object material, ModelData modelData) {
            dynamic gltfMaterial = material;
            dynamic channel;
            channel = gltfMaterial.FindChannel("Iridescence");
            Factor = GltfMaterialExtensionHelpers.GetChannelFactor(channel, "IridescenceFactor", 0f);
            IOR = GltfMaterialExtensionHelpers.GetChannelFactor(channel, "IndexOfRefraction", 1.3f);
            Texture = GltfMaterialExtensionHelpers.LoadTextureFromChannel(modelData, channel);
            channel = gltfMaterial.FindChannel("IridescenceThickness");
            ThicknessMinimum = GltfMaterialExtensionHelpers.GetChannelFactor(channel, "Minimum", 100f);
            ThicknessMaximum = GltfMaterialExtensionHelpers.GetChannelFactor(channel, "Maximum", 400f);
            ThicknessTexture = GltfMaterialExtensionHelpers.LoadTextureFromChannel(modelData, channel);
        }

        /// <summary>
        /// 附加着色器 defines（参考官方 getDefines 模式）
        /// </summary>
        public override void AppendDefines(IShaderDefineBuilder defines) {
            if (!IsEnabled) {
                return;
            }
            defines.AddMaterialExtension("IRIDESCENCE");
            if (Texture != null) {
                defines.AddTextureMap("IRIDESCENCE");
                if (Texture.HasUVTransform) {
                    defines.AddUVTransform("IRIDESCENCE");
                }
            }
            if (ThicknessTexture != null) {
                defines.AddTextureMap("IRIDESCENCE_THICKNESS");
                if (ThicknessTexture.HasUVTransform) {
                    defines.AddUVTransform("IRIDESCENCETHICKNESS");
                }
            }
        }
    }
}
