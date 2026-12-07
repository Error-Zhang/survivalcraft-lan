using System.Diagnostics.CodeAnalysis;

namespace Survivalcraft.Transport;

public sealed class PacketReassembler<TSource> where TSource : notnull {
    public const int DefaultMaximumPendingMessages = 8;
    public const int DefaultMaximumPendingBytes = 256 * 1024 * 1024;

    private readonly TimeSpan m_idleTimeout;
    private readonly TimeSpan m_cleanupInterval;
    private readonly int m_maximumPendingMessages;
    private readonly int m_maximumPendingBytes;
    private readonly Dictionary<(TSource Source, int MessageId), PartialMessage> m_messages = [];
    private int m_pendingBytes;
    private double m_lastCleanupTime;

    public PacketReassembler(TimeSpan idleTimeout, TimeSpan cleanupInterval)
        : this(idleTimeout, cleanupInterval, DefaultMaximumPendingMessages, DefaultMaximumPendingBytes) {
    }

    public PacketReassembler(TimeSpan idleTimeout, TimeSpan cleanupInterval, int maximumPendingMessages, int maximumPendingBytes) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idleTimeout.Ticks);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cleanupInterval.Ticks);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPendingMessages);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPendingBytes);
        m_idleTimeout = idleTimeout;
        m_cleanupInterval = cleanupInterval;
        m_maximumPendingMessages = maximumPendingMessages;
        m_maximumPendingBytes = maximumPendingBytes;
    }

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
            if (m_messages.Count >= m_maximumPendingMessages
                || fragment.TotalLength > m_maximumPendingBytes - m_pendingBytes) {
                return false;
            }
            message = new PartialMessage(fragment.TotalLength, fragmentSize);
            m_messages.Add(key, message);
            m_pendingBytes += fragment.TotalLength;
        }
        else if (message.Buffer.Length != fragment.TotalLength || message.FragmentSize != fragmentSize) {
            RemoveMessage(key, message);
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
        RemoveMessage(key, message);
        return true;
    }

    public void Cleanup(double nowSeconds) {
        if (nowSeconds - m_lastCleanupTime < m_cleanupInterval.TotalSeconds) {
            return;
        }

        m_lastCleanupTime = nowSeconds;
        List<(TSource Source, int MessageId)>? expiredKeys = null;
        foreach (var (key, message) in m_messages) {
            if (nowSeconds - message.LastUpdateTime > m_idleTimeout.TotalSeconds) {
                expiredKeys ??= [];
                expiredKeys.Add(key);
            }
        }

        if (expiredKeys is not null) {
            foreach ((TSource source, int messageId) in expiredKeys) {
                (TSource Source, int MessageId) key = (source, messageId);
                if (m_messages.TryGetValue(key, out PartialMessage? message)) {
                    RemoveMessage(key, message);
                }
            }
        }
    }

    void RemoveMessage((TSource Source, int MessageId) key, PartialMessage message) {
        if (m_messages.Remove(key)) {
            m_pendingBytes -= message.Buffer.Length;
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
