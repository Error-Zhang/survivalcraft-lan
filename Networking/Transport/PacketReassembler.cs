using System.Diagnostics.CodeAnalysis;

namespace Survivalcraft.Transport;

public sealed class PacketReassembler<TSource>(TimeSpan idleTimeout, TimeSpan cleanupInterval) where TSource : notnull {
    private readonly Dictionary<(TSource Source, int MessageId), PartialMessage> m_messages = [];
    private double m_lastCleanupTime;

    public bool TryReceive(
        ReadOnlySpan<byte> frame,
        TSource source,
        int configuredFragmentSize,
        double nowSeconds,
        [NotNullWhen(true)] out byte[]? payload
    ) {
        payload = null;
        if (!PacketFragmenter.TryReadFrame(frame, out PacketFragmenter.FragmentHeader? header, out ReadOnlySpan<byte> body)) {
            return false;
        }
        if (header is not { } fragment) {
            payload = body.ToArray();
            return true;
        }

        int fragmentSize = PacketFragmenter.ClampSize(configuredFragmentSize);
        if (fragment.Offset % fragmentSize != 0 || body.Length != Math.Min(fragmentSize, fragment.TotalLength - fragment.Offset)) {
            return false;
        }

        var key = (source, fragment.MessageId);
        if (!m_messages.TryGetValue(key, out PartialMessage? message)) {
            message = new PartialMessage(fragment.TotalLength, fragmentSize);
            m_messages.Add(key, message);
        }
        else if (message.Buffer.Length != fragment.TotalLength || message.FragmentSize != fragmentSize) {
            m_messages.Remove(key);
            return false;
        }

        int index = fragment.Offset / fragmentSize;
        if (!message.Received[index]) {
            body.CopyTo(message.Buffer.AsSpan(fragment.Offset));
            message.Received[index] = true;
            message.ReceivedFragments++;
        }

        message.LastUpdateTime = nowSeconds;
        if (message.ReceivedFragments != message.Received.Length) {
            return false;
        }

        payload = message.Buffer;
        m_messages.Remove(key);
        return true;
    }

    public void Cleanup(double nowSeconds) {
        if (nowSeconds - m_lastCleanupTime < cleanupInterval.TotalSeconds) {
            return;
        }

        m_lastCleanupTime = nowSeconds;
        List<(TSource Source, int MessageId)>? expiredKeys = null;
        foreach (var (key, message) in m_messages) {
            if (nowSeconds - message.LastUpdateTime > idleTimeout.TotalSeconds) {
                expiredKeys ??= [];
                expiredKeys.Add(key);
            }
        }

        if (expiredKeys is not null) {
            foreach ((TSource source, int messageId) in expiredKeys) {
                m_messages.Remove((source, messageId));
            }
        }
    }

    private sealed class PartialMessage(int totalLength, int fragmentSize) {
        public byte[] Buffer { get; } = new byte[totalLength];
        public int FragmentSize { get; } = fragmentSize;
        public bool[] Received { get; } = new bool[1 + (totalLength - 1) / fragmentSize];
        public int ReceivedFragments { get; set; }
        public double LastUpdateTime { get; set; }
    }
}
