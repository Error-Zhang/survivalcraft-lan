using System.Xml.Linq;

namespace Game.IContentReader {
    public class XmlReader : IContentReader {
        public override string Type => "System.Xml.Linq.XElement";
        public override string[] DefaultSuffix => ["xml", "xdb"];
        public override object Get(ContentInfo[] contents) {
            using Stream stream = contents[0].OpenRead();
            return XElement.Load(stream);
        }
    }
}
