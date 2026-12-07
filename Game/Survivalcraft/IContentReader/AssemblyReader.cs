using System.Reflection;

namespace Game.IContentReader {
    public class AssemblyReader : IContentReader {
        public override string Type => "System.Reflection.Assembly";
        public override string[] DefaultSuffix => ["dll"];
#pragma warning disable IL2026
        public override object Get(ContentInfo[] contents) => Assembly.Load(contents[0].CopyBytes());
#pragma warning restore IL2026
    }
}
