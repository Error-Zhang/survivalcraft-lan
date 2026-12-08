namespace Engine.Media {
    /// <summary>
    /// 模型材质扩展的通用运行时能力。
    /// 格式适配器负责把外部格式转换成这些运行时数据。
    /// </summary>
    public abstract class MaterialExtension {
        public abstract string ExtensionName { get; }

        public abstract bool IsEnabled { get; }

        public abstract IEnumerable<MaterialTextureSlot> GetTextureSlots();

        public abstract void LoadFromSource(object sourceMaterial, ModelData modelData);

        public virtual void AppendDefines(IShaderDefineBuilder defines) {
            if (IsEnabled) {
                string shortName = ExtensionName.Replace("KHR_materials_", "").ToUpper();
                defines.AddMaterialExtension(shortName);
            }
        }

        public virtual string GetShaderDefineName() {
            string shortName = ExtensionName.Replace("KHR_materials_", "").ToUpper();
            return $"MATERIAL_{shortName}";
        }
    }
}
