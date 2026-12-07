using Engine.Graphics;

namespace Game.IContentReader {
    public class CompressedTexture2DReader : IContentReader {
        public override string Type => "Engine.Graphics.CompressedTexture2D";
        public override string[] DefaultSuffix => ["astc", "astcsrgb"];

        public override object Get(ContentInfo[] contents) {
            ContentInfo contentInfo = contents[0];
            using Stream stream = contentInfo.OpenRead();
            return string.Equals(contentInfo.ContentSuffix, ".astcsrgb", StringComparison.OrdinalIgnoreCase)
                ? CompressedTexture2D.Load(stream, false)
                : CompressedTexture2D.Load(stream);
        }
    }
}
