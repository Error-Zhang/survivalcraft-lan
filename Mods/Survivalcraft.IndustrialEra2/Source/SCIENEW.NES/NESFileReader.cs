using Game;
using Game.IContentReader;

namespace SCIENEW.NES;

public class NESFileReader : IContentReader
{
	public override string Type => "SCIENEW.NES.NESFile";

	public override string[] DefaultSuffix => new string[1] { "nes" };

	public override object Get(ContentInfo[] contents)
	{
		return new NESFile(contents[0].CopyBytes(), contents[0].Filename);
	}
}
