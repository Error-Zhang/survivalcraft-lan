using Engine.Graphics;

namespace Engine.Media {
    /// <summary>
    /// 模型纹理的内存图像。该类型只保存运行时需要的字节和格式元数据，避免共享模型层依赖具体模型格式库。
    /// </summary>
    public sealed class ModelImageData {
        readonly byte[] m_content;

        public ModelImageData(ReadOnlyMemory<byte> content, string mimeType = null, string sourcePath = null) {
            m_content = content.ToArray();
            MimeType = mimeType;
            SourcePath = sourcePath;
        }

        public ReadOnlyMemory<byte> Content => m_content;

        public string MimeType { get; }

        public string SourcePath { get; }

        public bool IsEmpty => m_content.Length == 0;

        public bool IsDds => HasMimeOrExtension("dds", "dds");

        public bool IsKtx2 => HasMimeOrExtension("ktx2", "ktx2");

        public bool IsXnb => HasMimeOrExtension("x-xnb", "xnb");

        public Stream Open() => new MemoryStream(m_content, writable: false);

        bool HasMimeOrExtension(string mimeFragment, string extension) {
            if (MimeType?.Contains(mimeFragment, StringComparison.OrdinalIgnoreCase) == true) {
                return true;
            }
            return SourcePath != null
                && Path.GetExtension(SourcePath).Equals($".{extension}", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// 与具体文件格式无关的纹理采样器描述。
    /// </summary>
    public sealed class ModelTextureSampler {
        public ModelTextureSampler(
            string minFilter,
            string magFilter,
            string wrapS,
            string wrapT) {
            MinFilter = minFilter;
            MagFilter = magFilter;
            WrapS = wrapS;
            WrapT = wrapT;
        }

        public string MinFilter { get; }

        public string MagFilter { get; }

        public string WrapS { get; }

        public string WrapT { get; }
    }

    /// <summary>
    /// 纹理类型枚举
    /// </summary>
    public enum ModelTextureType {
        None,
        BaseColor, // sRGB
        Normal, // Linear
        MetallicRoughness, // Linear
        Occlusion, // Linear
        Emissive // sRGB
    }

    /// <summary>
    /// 纹理信息（支持延迟加载）
    /// </summary>
    public class ModelTextureInfo {
        /// <summary>
        /// 纹理名称
        /// </summary>
        public string Name;

        /// <summary>
        /// 纹理类型
        /// </summary>
        public ModelTextureType Type;

        /// <summary>
        /// 是否为 sRGB 颜色空间
        /// </summary>
        public bool IsSrgb;

        /// <summary>
        /// 原始图像数据（用于延迟加载）
        /// </summary>
        public ModelImageData SourceImage;

        /// <summary>
        /// 采样器状态（从 glTF TextureSampler 转换）
        /// </summary>
        public SamplerState SamplerState { get; private set; }

        /// <summary>
        /// 从格式适配器提供的采样器描述创建 SamplerState
        /// </summary>
        public static SamplerState CreateSamplerState(ModelTextureSampler sampler) {
            if (sampler == null) {
                return SamplerState.LinearWrap;
            }
            SamplerState state = new();

            // 设置过滤模式
            state.FilterMode = TranslateFilterMode(sampler.MinFilter, sampler.MagFilter);

            // 设置环绕模式
            state.AddressModeU = TranslateAddressMode(sampler.WrapS);
            state.AddressModeV = TranslateAddressMode(sampler.WrapT);
            return state;
        }

        /// <summary>
        /// 设置采样器状态
        /// </summary>
        public void SetSampler(ModelTextureSampler sampler) {
            SamplerState = CreateSamplerState(sampler);
        }

        public static TextureFilterMode TranslateFilterMode(string minFilter, string magFilter) {
            // glTF 默认：LINEAR (minFilter) 和 LINEAR (magFilter)
            return (minFilter, magFilter) switch {
                ("NEAREST", "NEAREST") => TextureFilterMode.Point,
                ("LINEAR", "NEAREST") => TextureFilterMode.MinLinearMagPointMipPoint,
                ("NEAREST_MIPMAP_NEAREST", "NEAREST") => TextureFilterMode.Point,
                ("LINEAR_MIPMAP_NEAREST", "NEAREST") => TextureFilterMode.MinLinearMagPointMipPoint,
                ("NEAREST_MIPMAP_LINEAR", "NEAREST") => TextureFilterMode.MinLinearMagPointMipLinear,
                ("LINEAR_MIPMAP_LINEAR", "NEAREST") => TextureFilterMode.MinLinearMagPointMipLinear,
                ("NEAREST", "LINEAR") => TextureFilterMode.MinPointMagLinearMipPoint,
                ("LINEAR", "LINEAR") => TextureFilterMode.Linear,
                ("NEAREST_MIPMAP_NEAREST", "LINEAR") => TextureFilterMode.MinPointMagLinearMipPoint,
                ("LINEAR_MIPMAP_NEAREST", "LINEAR") => TextureFilterMode.LinearMipPoint,
                ("NEAREST_MIPMAP_LINEAR", "LINEAR") => TextureFilterMode.MinPointMagLinearMipLinear,
                ("LINEAR_MIPMAP_LINEAR", "LINEAR") => TextureFilterMode.Linear,
                _ => TextureFilterMode.Linear
            };
        }

        public static TextureAddressMode TranslateAddressMode(string wrapMode) {
            return wrapMode switch {
                "CLAMP_TO_EDGE" => TextureAddressMode.Clamp,
                "MIRRORED_REPEAT" => TextureAddressMode.MirrorWrap,
                _ => TextureAddressMode.Wrap // REPEAT is default
            };
        }
    }
}
