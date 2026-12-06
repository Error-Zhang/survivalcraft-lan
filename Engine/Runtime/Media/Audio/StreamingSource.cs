using System.Buffers;

namespace Engine.Media;

public abstract class StreamingSource : IDisposable {
    public abstract int ChannelsCount { get; }
    public abstract int SamplingFrequency { get; }
    public virtual long Position { get; set; }
    public abstract long BytesCount { get; }
    public virtual void Dispose() { }
    public abstract int Read(byte[] buffer, int offset, int count);
    public abstract StreamingSource Duplicate();

    public void CopyTo(Stream stream) {
        ArgumentNullException.ThrowIfNull(stream);
        int frameSize = 2 * ChannelsCount;
        int bufferSize = Math.Max(frameSize, 4096 - 4096 % frameSize);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(bufferSize);
        try {
            int bytesRead;
            while ((bytesRead = Read(buffer, 0, bufferSize)) > 0) {
                stream.Write(buffer, 0, bytesRead);
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
