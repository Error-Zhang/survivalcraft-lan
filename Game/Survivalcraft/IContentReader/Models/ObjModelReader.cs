namespace Game.IContentReader {
    public class ObjModelReader : IContentReader {
        public override string Type => "Game.ObjModel";
        public override string[] DefaultSuffix => ["obj"];
        public override object Get(ContentInfo[] contents) {
            using Stream stream = contents[0].OpenRead();
            return Game.ObjModelReader.Load(stream);
        }
    }
}
