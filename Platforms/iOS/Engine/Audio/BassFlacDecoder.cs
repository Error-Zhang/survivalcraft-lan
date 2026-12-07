using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Engine.Media;
using ObjCRuntime;
using Un4seen.Bass;
using Un4seen.Bass.AddOn.Flac;

namespace Engine.Platform;

static class BassFlacDecoder {
    static readonly BASS_FILEPROCS s_fileProcedures = new(CloseProc, LengthProc, ReadProc, SeekProc);

#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => Flac.SetDecoder(Open);
#pragma warning restore CA2255

    static StreamingSource Open(Stream source) {
        CallbackState state = new(source);
        GCHandle callback = GCHandle.Alloc(state);
        int channel = 0;
        try {
            channel = BassFlac.BASS_FLAC_StreamCreateFileUser(BASSStreamSystem.STREAMFILE_NOBUFFER,
                BASSFlag.BASS_STREAM_DECODE, s_fileProcedures, GCHandle.ToIntPtr(callback));
            state.ThrowIfFailed();
            if (channel == 0) {
                throw new InvalidDataException($"BASS 无法打开 FLAC：{Bass.BASS_ErrorGetCode()}。");
            }

            BASS_CHANNELINFO info = Bass.BASS_ChannelGetInfo(channel);
            if (info == null || info.chans is < 1 or > 2 || info.freq is < 8000 or > 192000) {
                throw new InvalidDataException("BASS 返回了无效的 FLAC 音频格式。");
            }
            using MemoryStream pcm = new();
            ReadPcm(channel, state, pcm);
            if (pcm.Length % (info.chans * sizeof(short)) != 0) {
                throw new InvalidDataException("FLAC 解码结果包含不完整的 PCM 帧。");
            }
            pcm.TryGetBuffer(out ArraySegment<byte> samples);
            return new PcmSource(samples, info.chans, info.freq);
        }
        finally {
            try {
                if (channel != 0) {
                    Bass.BASS_StreamFree(channel);
                }
            }
            finally {
                callback.Free();
            }
        }
    }

    static void ReadPcm(int channel, CallbackState state, MemoryStream pcm) {
        const int blockSize = 8192;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(blockSize);
        try {
            while (true) {
                int read = Bass.BASS_ChannelGetData(channel, buffer, blockSize);
                state.ThrowIfFailed();
                if (read > 0) {
                    pcm.Write(buffer, 0, read);
                    continue;
                }
                if (read == 0 || Bass.BASS_ErrorGetCode() == BASSError.BASS_ERROR_ENDED) {
                    return;
                }
                throw new InvalidDataException($"BASS 读取 FLAC 失败：{Bass.BASS_ErrorGetCode()}。");
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    static CallbackState GetState(nint user) => (CallbackState)GCHandle.FromIntPtr(user).Target;

    // 输入流归调用者，解码完成后直接复用已经生成的 PCM。
    [MonoPInvokeCallback(typeof(FILECLOSEPROC))]
    static void CloseProc(nint user) { }

    [MonoPInvokeCallback(typeof(FILELENPROC))]
    static long LengthProc(nint user) {
        CallbackState state = GetState(user);
        try {
            return state.Source.Length;
        }
        catch (Exception exception) {
            state.RecordFailure(exception);
            return 0;
        }
    }

    [MonoPInvokeCallback(typeof(FILESEEKPROC))]
    static bool SeekProc(long offset, nint user) {
        CallbackState state = GetState(user);
        try {
            return offset >= 0 && offset <= state.Source.Length && state.Source.Seek(offset, SeekOrigin.Begin) == offset;
        }
        catch (Exception exception) {
            state.RecordFailure(exception);
            return false;
        }
    }

    [MonoPInvokeCallback(typeof(FILEREADPROC))]
    static unsafe int ReadProc(nint buffer, int length, nint user) {
        CallbackState state = GetState(user);
        try {
            int read = state.Source.ReadAtLeast(new Span<byte>((void*)buffer, length), length, false);
            // BASS 无缓冲模式用 -1 表示文件结束。
            return read > 0 ? read : -1;
        }
        catch (Exception exception) {
            state.RecordFailure(exception);
            return -1;
        }
    }

    sealed class CallbackState(Stream source) {
        public Stream Source { get; } = source;

        ExceptionDispatchInfo m_failure;

        public void RecordFailure(Exception exception) => m_failure ??= ExceptionDispatchInfo.Capture(exception);

        public void ThrowIfFailed() => m_failure?.Throw();
    }

    sealed class PcmSource(ArraySegment<byte> samples, int channels, int sampleRate) : StreamingSource {
        readonly MemoryStream m_pcm = new(samples.Array, samples.Offset, samples.Count, writable: false);

        public override int ChannelsCount => channels;
        public override int SamplingFrequency => sampleRate;
        public override long BytesCount => samples.Count;
        int FrameSize => channels * sizeof(short);

        public override long Position {
            get => m_pcm.Position / FrameSize;
            set {
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                ArgumentOutOfRangeException.ThrowIfGreaterThan(value, BytesCount / FrameSize);
                m_pcm.Position = value * FrameSize;
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => m_pcm.Read(buffer, offset, count);

        public override StreamingSource Duplicate() => new PcmSource(samples, channels, sampleRate);

        public override void Dispose() => m_pcm.Dispose();
    }
}
