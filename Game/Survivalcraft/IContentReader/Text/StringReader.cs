namespace Game.IContentReader {
    public class StringReader : IContentReader {
        public override string Type => "System.String";
        public override string[] DefaultSuffix => ["txt"];
        public override object Get(ContentInfo[] contents) {
            using StreamReader reader = new(contents[0].OpenRead());
            return reader.ReadToEnd();
        }
    }
}
