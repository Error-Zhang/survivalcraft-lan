using Engine.Graphics;

namespace Game.IContentReader {
    public class ShaderReader : IContentReader {
        public override string Type => "Engine.Graphics.Shader";
        public override string[] DefaultSuffix => ["vsh", "psh"];

        public override object Get(ContentInfo[] contents) {
            ShaderMacro[] shaderMacros = contents[0].Filename.StartsWith("AlphaTested") ? [new ShaderMacro("ALPHATESTED")] : [];
            using StreamReader vertexSource = new(contents[0].OpenRead());
            using StreamReader pixelSource = new(contents[1].OpenRead());
            return new Shader(vertexSource.ReadToEnd(), pixelSource.ReadToEnd(), shaderMacros);
        }
    }
}
