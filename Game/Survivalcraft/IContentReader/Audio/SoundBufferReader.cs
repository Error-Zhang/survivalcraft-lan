using Engine.Audio;

namespace Game.IContentReader {
    public class SoundBufferReader : IContentReader {
        public override string Type => "Engine.Audio.SoundBuffer";
        public override string[] DefaultSuffix => ["flac", "wav", "ogg", "mp3"];
        public override object Get(ContentInfo[] contents) {
            using Stream stream = contents[0].OpenRead();
            return SoundBuffer.Load(stream);
        }
    }
}
