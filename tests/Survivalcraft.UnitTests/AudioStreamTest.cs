using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Engine.Audio;
using Engine.Media;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class AudioStreamTest {
    [Fact]
    public void SoundBufferReadsWholePcmFromAFragmentedStream() {
        using FragmentedStream input = new([1, 2, 3, 4, 5, 6, 7, 8, 9], seekable: false);
        using SoundBuffer buffer = new(input, 8, 2, 48000);

        Assert.Equal(2, buffer.SamplesCount);
        Assert.Equal(9, input.ReadByte());
    }

    [Fact]
    public void SoundBufferRejectsInvalidPcmBeforeAccessingTheAudioDevice() {
        byte[] bytes = new byte[8];
        using FragmentedStream truncated = new(bytes, seekable: false);

        Assert.Throws<ArgumentOutOfRangeException>(() => new SoundBuffer(bytes, int.MaxValue, 4, 1, 48000));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SoundBuffer(bytes, 0, 4, 0, 48000));
        Assert.Throws<ArgumentException>(() => new SoundBuffer(bytes, 0, 6, 2, 48000));
        Assert.Throws<EndOfStreamException>(() => new SoundBuffer(truncated, 12, 2, 48000));
    }

    [Fact]
    public void SavesTheRiffSizeInBytesAndRoundTripsStereoPcm() {
        using MemoryStream output = new();
        SoundData sound = new(2, 96000, 8) { Data = [-32768, 12, -34, 32767] };

        SoundData.Save(sound, output, SoundFileFormat.Wav);

        byte[] wav = output.ToArray();
        Assert.Equal(wav.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(4)));
        Assert.Equal(8, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(40)));
        Assert.True(output.CanWrite);

        output.Position = 0;
        SoundData result = SoundData.Load(output);
        Assert.Equal(sound.Data, result.Data);
        Assert.Equal(2, result.ChannelsCount);
        Assert.Equal(96000, result.SamplingFrequency);
        Assert.True(output.CanRead);
    }

    [Fact]
    public void LoadsForwardOnlyWavThroughOddChunkAndExtendedFormat() {
        byte[] wav = CreateWav();
        using FragmentedStream input = new(wav, seekable: false);

        SoundData sound = SoundData.Load(input);

        Assert.Equal(new short[] { 11, -22, 33, -44 }, sound.Data);
        Assert.Equal(48000, sound.SamplingFrequency);
        Assert.Equal(2, sound.ChannelsCount);
        Assert.Equal(0x51, input.ReadByte());
        Assert.True(input.CanRead);
    }

    [Fact]
    public void ProbesFromTheCurrentPositionAndLeavesItUnchanged() {
        byte[] wav = CreateWav();
        byte[] prefixed = [10, 20, 30, .. wav];
        using FragmentedStream input = new(prefixed, seekable: true);
        input.Position = 3;

        Assert.True(Wav.IsWavStream(input));
        Assert.Equal(3, input.Position);
        Assert.Equal(SoundFileFormat.Wav, SoundData.DetermineFileFormat(input));
        Assert.Equal(3, input.Position);
        Assert.Equal(new short[] { 11, -22, 33, -44 }, SoundData.Load(input).Data);
    }

    [Fact]
    public void CompressedAudioRequiresAnOptionalCodecRegistration() {
        using MemoryStream input = new("OggS"u8.ToArray());

        Assert.Throws<InvalidOperationException>(() => SoundData.Load(input, SoundFileFormat.Ogg));
    }

    [Fact]
    public void DuplicatingAndSeekingUseIndependentPcmFramePositions() {
        using FragmentedStream input = new(CreateWav(), seekable: false);
        using StreamingSource source = SoundData.Stream(input);
        byte[] bytes = new byte[4];

        source.Position = 1;
        using StreamingSource duplicate = source.Duplicate();
        Assert.Equal(1, source.Position);
        Assert.Equal(0, duplicate.Position);
        Assert.Equal(4, duplicate.Read(bytes, 0, bytes.Length));
        Assert.Equal(new short[] { 11, -22 }, MemoryMarshal.Cast<byte, short>(bytes).ToArray());
        Assert.Equal(4, source.Read(bytes, 0, bytes.Length));
        Assert.Equal(new short[] { 33, -44 }, MemoryMarshal.Cast<byte, short>(bytes).ToArray());
        Assert.Equal(0, source.Read(bytes, 0, bytes.Length));
        Assert.True(input.CanRead);
    }

    [Fact]
    public void RejectsDataOutsideTheRiffBoundaryAndForwardOnlyTruncation() {
        byte[] claimedTooLong = CreateWav();
        BinaryPrimitives.WriteInt32LittleEndian(claimedTooLong.AsSpan(54), 12);
        using MemoryStream malformed = new(claimedTooLong);

        Assert.Throws<InvalidDataException>(() => SoundData.Load(malformed));

        byte[] truncated = CreateWav()[..^4];
        using FragmentedStream input = new(truncated, seekable: false);
        Assert.Throws<EndOfStreamException>(() => SoundData.Load(input));
        Assert.True(input.CanRead);
    }

    [Fact]
    public void PeekStreamReplaysAllPrefixBytesAndSeeksWithinItsOwnWindow() {
        using FragmentedStream input = new([0, 1, 2, 3, 4, 5, 6, 7], seekable: true);
        input.Position = 2;
        using (PeekStream peek = new(input, 3, leaveOpen: true)) {
            Assert.Equal(new byte[] { 2, 3, 4 }, peek.InitialBytes.ToArray());
            Assert.Equal(6, peek.Length);
            Assert.Equal(2, peek.ReadByte());
            Assert.Equal(3, peek.Seek(2, SeekOrigin.Current));
            Assert.Equal(5, peek.ReadByte());
            Assert.Equal(1, peek.Seek(1, SeekOrigin.Begin));
            Assert.Equal(3, peek.ReadByte());
            Assert.Equal(5, peek.Seek(-1, SeekOrigin.End));
            Assert.Equal(7, peek.ReadByte());
        }
        Assert.True(input.CanRead);
    }

    [Fact]
    public void PeekStreamClosesOwnedInput() {
        FragmentedStream input = new([1, 2], seekable: false);
        using (PeekStream peek = new(input, 4)) {
            Assert.Equal(new byte[] { 1, 2 }, peek.InitialBytes.ToArray());
            Assert.Equal(1, peek.ReadByte());
            Assert.Equal(2, peek.ReadByte());
            Assert.Equal(-1, peek.ReadByte());
        }
        Assert.False(input.CanRead);
    }

    [Fact]
    public void StreamingCopyContinuesAfterAShortRead() {
        using StreamingSource source = new ShortSource();
        using MemoryStream output = new();

        source.CopyTo(output);

        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6 }, output.ToArray());
        Assert.True(output.CanWrite);
    }

    [Fact]
    public void StreamsTheCompleteBuiltInFlacIncludingTheLastPartialBuffer() {
        string filePath = Path.Combine(AppContext.BaseDirectory, "ExperienceCollected.flac");
        using Stream file = File.OpenRead(filePath);
        SoundData decoded = SoundData.Load(file);
        file.Position = 0;
        using StreamingSource source = SoundData.Stream(file);
        using MemoryStream pcm = new();

        source.CopyTo(pcm);

        Assert.Equal(20260, source.BytesCount);
        byte[] streamedPcm = pcm.ToArray();
        Assert.Equal(MemoryMarshal.AsBytes(decoded.Data.AsSpan()).ToArray(), streamedPcm);
        Assert.True(file.CanRead);

        // 使用文件的 STREAMINFO 校验值验证 PCM，避免两条读取路径同时出错时仍通过。
        Span<byte> expectedHash = stackalloc byte[16];
        file.Position = 26;
        file.ReadExactly(expectedHash);
        Assert.Equal(expectedHash.ToArray(), MD5.HashData(streamedPcm));

        using StreamingSource duplicate = source.Duplicate();
        int frameSize = source.ChannelsCount * sizeof(short);
        int totalFrames = streamedPcm.Length / frameSize;
        int[] positions = [totalFrames - 16, 0, totalFrames / 2, totalFrames];
        byte[] sample = new byte[16 * frameSize];
        foreach (int position in positions) {
            source.Position = position;
            int read = source.Read(sample, 0, sample.Length);
            Assert.Equal(position == totalFrames ? 0 : sample.Length, read);
            Assert.Equal(streamedPcm.AsSpan(position * frameSize, read).ToArray(), sample.AsSpan(0, read).ToArray());
        }
        Assert.Equal(0, duplicate.Position);
        Assert.Equal(sample.Length, duplicate.Read(sample, 0, sample.Length));
        Assert.Equal(streamedPcm.AsSpan(0, sample.Length).ToArray(), sample);
    }
    static byte[] CreateWav() {
        using MemoryStream output = new();
        using BinaryWriter writer = new(output, Encoding.UTF8, leaveOpen: true);
        writer.Write("RIFF"u8);
        writer.Write(58);
        writer.Write("WAVEJUNK"u8);
        writer.Write(3);
        writer.Write(new byte[4]);
        writer.Write("fmt "u8);
        writer.Write(18);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(48000);
        writer.Write(192000);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write((short)0);
        writer.Write("data"u8);
        writer.Write(8);
        writer.Write((short)11);
        writer.Write((short)-22);
        writer.Write((short)33);
        writer.Write((short)-44);
        writer.Write((byte)0x51);
        return output.ToArray();
    }

    sealed class FragmentedStream(byte[] bytes, bool seekable) : Stream {
        readonly MemoryStream m_stream = new(bytes);

        public override bool CanRead => m_stream.CanRead;
        public override bool CanWrite => false;
        public override bool CanSeek => seekable && m_stream.CanSeek;
        public override long Length => CanSeek ? m_stream.Length : throw new NotSupportedException();
        public override long Position {
            get => CanSeek ? m_stream.Position : throw new NotSupportedException();
            set {
                if (!CanSeek) {
                    throw new NotSupportedException();
                }
                m_stream.Position = value;
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => m_stream.Read(buffer, offset, Math.Min(count, 2));
        public override int Read(Span<byte> buffer) => m_stream.Read(buffer[..Math.Min(buffer.Length, 2)]);
        public override int ReadByte() => m_stream.ReadByte();
        public override long Seek(long offset, SeekOrigin origin) =>
            CanSeek ? m_stream.Seek(offset, origin) : throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() { }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                m_stream.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    sealed class ShortSource : StreamingSource {
        public override int ChannelsCount => 1;
        public override int SamplingFrequency => 8000;
        public override long BytesCount => 6;

        public override int Read(byte[] buffer, int offset, int count) {
            if (Position >= 3) {
                return 0;
            }
            int first = (int)Position * 2 + 1;
            buffer[offset] = (byte)first;
            buffer[offset + 1] = (byte)(first + 1);
            Position++;
            return 2;
        }

        public override StreamingSource Duplicate() => new ShortSource();
    }
}
