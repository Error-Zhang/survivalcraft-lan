namespace Engine.Media;

public sealed class PeekStream : Stream {
    Stream m_stream;
    readonly byte[] m_prefix;
    readonly long m_start;
    readonly bool m_leaveOpen;
    readonly int m_prefixLength;
    long m_position;

    public PeekStream(Stream stream, int peekSize, bool leaveOpen = false) {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfNegative(peekSize);
        if (!stream.CanRead) {
            throw new ArgumentException("Stream is not readable.", nameof(stream));
        }

        m_stream = stream;
        m_leaveOpen = leaveOpen;
        try {
            m_start = stream.CanSeek ? stream.Position : 0;
            m_prefix = new byte[peekSize];
            m_prefixLength = stream.ReadAtLeast(m_prefix, peekSize, false);
        }
        catch {
            if (!leaveOpen) {
                stream.Dispose();
            }
            throw;
        }
    }

    public ReadOnlySpan<byte> InitialBytes => m_prefix.AsSpan(0, m_prefixLength);

    public MemoryStream GetInitialBytesStream() => new(m_prefix, 0, m_prefixLength, writable: false);

    public override bool CanRead => m_stream?.CanRead ?? false;
    public override bool CanWrite => false;
    public override bool CanSeek => m_stream?.CanSeek ?? false;
    public override long Length => GetStream().Length - m_start;

    public override long Position {
        get {
            Stream stream = GetStream();
            return stream.CanSeek ? m_position : throw new NotSupportedException();
        }
        set {
            Stream stream = GetStream();
            if (!stream.CanSeek) {
                throw new NotSupportedException();
            }
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            // 前缀范围内由缓存提供数据，底层游标保持在缓存末尾。
            stream.Position = checked(m_start + Math.Max(value, m_prefixLength));
            m_position = value;
        }
    }

    public override long Seek(long offset, SeekOrigin origin) {
        Position = origin switch {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => checked(Position + offset),
            SeekOrigin.End => checked(Length + offset),
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        return m_position;
    }

    public override int Read(byte[] buffer, int offset, int count) {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer) {
        Stream stream = GetStream();
        int bytesRead = 0;
        if (m_position < m_prefixLength) {
            int fromPrefix = Math.Min(m_prefixLength - (int)m_position, buffer.Length);
            m_prefix.AsSpan((int)m_position, fromPrefix).CopyTo(buffer);
            m_position += fromPrefix;
            bytesRead = fromPrefix;
        }

        if (bytesRead < buffer.Length) {
            int fromStream = stream.Read(buffer[bytesRead..]);
            m_position += fromStream;
            bytesRead += fromStream;
        }
        return bytesRead;
    }

    public override int ReadByte() {
        Stream stream = GetStream();
        if (m_position < m_prefixLength) {
            return m_prefix[(int)m_position++];
        }
        int value = stream.ReadByte();
        if (value >= 0) {
            m_position++;
        }
        return value;
    }

    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override void Flush() { }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            Stream stream = m_stream;
            m_stream = null;
            if (!m_leaveOpen) {
                stream?.Dispose();
            }
        }
        base.Dispose(disposing);
    }

    Stream GetStream() => m_stream ?? throw new ObjectDisposedException(nameof(PeekStream));
}
