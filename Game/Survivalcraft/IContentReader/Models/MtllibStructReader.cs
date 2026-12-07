namespace Game.IContentReader {
    public class MtllibStructReader : IContentReader {
        public override string Type => "Game.MtllibStruct";
        public override string[] DefaultSuffix => ["mtl"];
        public override object Get(ContentInfo[] contents) {
            using Stream stream = contents[0].OpenRead();
            return MtllibStruct.Load(stream);
        }
    }
}
