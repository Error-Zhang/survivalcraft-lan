using System.Buffers.Binary;
using Survivalcraft.Transport;

// 固定字节由现有 LiteNetLib 2.0.1 发送路径生成，包含两种数据转发方向。
(RelayMessageType Type, string Hex)[] legacyFrames = [
    (RelayMessageType.CreateRoom, "4C5243530101"),
    (RelayMessageType.RoomCreated, "4C5243530102050041343146"),
    (RelayMessageType.RoomCreated, "4C52435301020500413431460700313233343536"),
    (RelayMessageType.JoinRoom, "4C5243530103050041343146"),
    (RelayMessageType.JoinAccepted, "4C524353010402010000"),
    (RelayMessageType.JoinRejected, "4C52435301050D00E688BFE997B4E5B7B2E6BBA1"),
    (RelayMessageType.PeerJoined, "4C524353010602010000"),
    (RelayMessageType.PeerLeft, "4C524353010702010000"),
    (RelayMessageType.DataToHost, "4C52435301080300880177"),
    (RelayMessageType.DataToHost, "4C5243530108020100000300880177"),
    (RelayMessageType.DataToPeer, "4C5243530109020100000300880177"),
    (RelayMessageType.DataToPeer, "4C52435301090300880177"),
    (RelayMessageType.CloseRoom, "4C524353010A")
];

foreach ((RelayMessageType expectedType, string hex) in legacyFrames) {
    byte[] legacyFrame = Convert.FromHexString(hex);
    ReadOnlySpan<byte> expectedBody = legacyFrame.AsSpan(RelayFrameCodec.HeaderSize);
    Verify(RelayFrameCodec.TryReadFrame(legacyFrame, out RelayMessageType actualType, out ReadOnlySpan<byte> actualBody),
        $"无法读取 {expectedType} 的现有帧。");
    Verify(actualType == expectedType && actualBody.SequenceEqual(expectedBody), $"读取 {expectedType} 的结果与现有格式不一致。");

    byte[] encoded = new byte[legacyFrame.Length];
    expectedBody.CopyTo(encoded.AsSpan(RelayFrameCodec.HeaderSize));
    Verify(RelayFrameCodec.TryWriteHeader(encoded, expectedType), $"无法写入 {expectedType} 的帧头。");
    Verify(encoded.AsSpan().SequenceEqual(legacyFrame), $"写入 {expectedType} 后的字节与现有格式不一致。");
}

byte[] shortHeader = [1, 2, 3, 4, 5];
Verify(!RelayFrameCodec.TryWriteHeader(shortHeader, RelayMessageType.JoinRoom) && shortHeader.AsSpan().SequenceEqual(new byte[] { 1, 2, 3, 4, 5 }),
    "剩余空间不足时应保留原字节。");
foreach (string hex in new[] { "4C52435301", "005243530101", "4C5243530201" }) {
    Verify(!RelayFrameCodec.TryReadFrame(Convert.FromHexString(hex), out _, out _), "帧头不完整或版本、标识不匹配时应拒绝读取。");
}

VerifyRelayMessageCodec();

Console.WriteLine($"中继协议验证通过，共 {legacyFrames.Length} 个现有帧向量。");

LanDiscoveryVerification.Run();

VerifyPacketFragments();
Console.WriteLine("联机分片验证通过，覆盖线格式、长度边界、乱序与重复、来源隔离、过期及压缩载荷恢复。");

VerifyConnectionRegistry();
Console.WriteLine("连接索引验证通过，覆盖双向查询、重复登记、移除和清空。");

VerifyRelayRoomCore();
Console.WriteLine("中继房间核心验证通过，覆盖创建、加入、编号、满员和房主退出。");

static void VerifyConnectionRegistry() {
    ConnectionRegistry<int, string> connections = new();
    string first = new('a', 5);
    string second = new('a', 5);
    Verify(connections.TryAdd(1, first) && connections.TryAdd(2, second), "值相等但实例不同的连接应独立登记。");
    Verify(!connections.TryAdd(2, "other") && !connections.TryAdd(3, first), "已有编号或连接应保留原登记。");
    Verify(connections.Connections.Count == 2
        && connections.TryGetConnection(1, out string? existing) && ReferenceEquals(existing, first)
        && connections.TryGetId(second, out int id) && id == 2, "编号和连接的双向查询应对应。");
    Verify(connections.Remove(1, out string? removed) && ReferenceEquals(removed, first)
        && !connections.TryGetId(first, out _) && !connections.TryGetConnection(1, out _),
        "移除时应同时更新两边索引。");
    Verify(connections.TryAdd(1, first), "移除后编号和连接应可重新登记。");
    connections.Clear();
    Verify(connections.Connections.Count == 0 && !connections.TryGetId(first, out _) && !connections.TryGetId(second, out _),
        "清空时应移除所有反向索引。");
}

static void VerifyRelayRoomCore() {
    RelayRoomCore<object> core = new();
    object host = new();
    object firstPeer = new();
    object secondPeer = new();

    Verify(core.TryCreateRoom("A41F", host, out RelayRoom<object> room)
        && ReferenceEquals(room.Host, host)
        && core.Rooms.Count == 1, "房间核心未创建房主房间。");
    Verify(!core.TryCreateRoom("A41F", new object(), out _), "重复房间码不应覆盖现有房间。");
    Verify(core.TryJoinRoom("A41F", firstPeer, 1, out RelayRoom<object> joined, out int firstId)
        && ReferenceEquals(joined, room)
        && firstId == 1, "第一个成员未获得稳定连接编号。");
    Verify(!core.TryJoinRoom("A41F", secondPeer, 1, out _, out _), "超过房间人数上限的成员不应加入。");

    Verify(core.TryRemove(firstPeer, out RelayRoomRemoval<object> firstRemoval)
        && !firstRemoval.HostRemoved
        && firstRemoval.ConnectionId == 1
        && firstRemoval.DisconnectedPeers.Count == 0, "成员退出未返回正确移除结果。");
    Verify(core.TryJoinRoom("A41F", secondPeer, 1, out _, out int secondId)
        && secondId == 2, "移除成员后连接编号不应回退复用。");

    Verify(core.TryRemove(host, out RelayRoomRemoval<object> hostRemoval)
        && hostRemoval.HostRemoved
        && hostRemoval.DisconnectedPeers.Count == 1
        && ReferenceEquals(hostRemoval.DisconnectedPeers[0], secondPeer)
        && core.Rooms.Count == 0, "房主退出未清理房间和剩余成员。");
}

static void VerifyPacketFragments() {
    const int fragmentSize = 4096;
    byte[] data = Enumerable.Range(0, fragmentSize + 1).Select(i => (byte)i).ToArray();
    PacketReassembler<int> reassembler = new(TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(1));

    foreach ((int length, string prefix) in new[] { (0, "0000"), (3, "0300"), (fragmentSize, "0010") }) {
        byte[] direct = PacketFragmenter.Fragment(data.AsMemory(0, length), fragmentSize).Single();
        byte[] expected = Convert.FromHexString(prefix).Concat(data.Take(length)).ToArray();
        Verify(direct.AsSpan().SequenceEqual(expected), $"载荷长度 {length} 的直发帧与原格式不一致。");
        Verify(reassembler.TryReceive(direct, 1, fragmentSize, 1, out byte[]? decoded) && decoded.AsSpan().SequenceEqual(data.AsSpan(0, length)),
            $"载荷长度 {length} 的直发帧未恢复。");
    }

    // 这组帧由迁移前 PacketFragment 使用 LiteNetLib 2.0.1 实际生成。
    byte[][] frames = PacketFragmenter.Fragment(data, fragmentSize).ToArray();
    byte[] legacyFirst = Convert.FromHexString("4B43464E0202000000011000000000000000100010")
        .Concat(data.Take(fragmentSize)).ToArray();
    byte[] legacyLast = Convert.FromHexString("4B43464E020200000001100000001000000100010000");
    Verify(frames.Length == 2 && frames[0].AsSpan().SequenceEqual(legacyFirst) && frames[1].AsSpan().SequenceEqual(legacyLast),
        "超过分片阈值一个字节时，两帧都应与原格式一致。");

    Verify(!reassembler.TryReceive(legacyLast, 1, fragmentSize, 2, out _), "最后一片先收到时应继续等待。");
    Verify(!reassembler.TryReceive(legacyLast, 1, fragmentSize, 3, out _), "同一分片重复到达时应继续等待。");
    Verify(!reassembler.TryReceive(legacyFirst, 2, fragmentSize, 4, out _), "不同来源的同一编号应独立组装。");
    Verify(reassembler.TryReceive(legacyFirst, 1, fragmentSize, 5, out byte[]? first) && first.AsSpan().SequenceEqual(data),
        "乱序分片未恢复原载荷。");
    Verify(reassembler.TryReceive(legacyLast, 2, fragmentSize, 6, out byte[]? second) && second.AsSpan().SequenceEqual(data),
        "第二个来源的分片未独立恢复。");

    foreach ((int configuredSize, int clampedSize) in new[] { (1, 256), (int.MaxValue, 60 * 1024) }) {
        byte[] exactSize = new byte[clampedSize];
        Verify(PacketFragmenter.Fragment(exactSize, configuredSize).Single().Length == clampedSize + 2,
            "恰好达到配置边界的载荷应直发。");
        byte[] exactMultiple = new byte[clampedSize * 2];
        byte[][] pair = PacketFragmenter.Fragment(exactMultiple, configuredSize).ToArray();
        Verify(pair.Length == 2 && pair[0].Length == pair[1].Length,
            "载荷长度为片长整数倍时，两片应同长。");
        Verify(!reassembler.TryReceive(pair[0], 1, configuredSize, 7, out _)
            && reassembler.TryReceive(pair[1], 1, configuredSize, 7, out byte[]? result)
            && result.AsSpan().SequenceEqual(exactMultiple), "配置边界的完整分片未恢复。");
    }

    Verify(!reassembler.TryReceive(legacyFirst, 1, fragmentSize, 8, out _), "收到第一片应继续等待。");
    PacketReassembler<int> limited = new(TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(1), maximumPendingMessages: 1, maximumPendingBytes: 10_000);
    Verify(!limited.TryReceive(frames[0], 7, fragmentSize, 8, out _), "受限组包器应接受首个未完成消息。");
    Verify(!limited.TryReceive(frames[0], 8, fragmentSize, 8, out _), "超过并发消息数的分片不应继续申请内存。");
    Verify(limited.TryReceive(frames[1], 7, fragmentSize, 8, out byte[]? limitedPayload)
        && limitedPayload.AsSpan().SequenceEqual(data), "受限组包器仍应完成允许的消息。");
    byte[] oversizedHeader = legacyFirst.ToArray();
    BinaryPrimitives.WriteInt32LittleEndian(oversizedHeader.AsSpan(9), PacketFragmenter.MaximumMessageLength + 1);
    Verify(!reassembler.TryReceive(oversizedHeader, 5, fragmentSize, 8, out _), "超过传输层上限的分片不应申请内存。");
    reassembler.Cleanup(23);
    reassembler.Cleanup(23.5);
    Verify(reassembler.TryReceive(legacyLast, 1, fragmentSize, 23.5, out byte[]? deadline) && deadline.AsSpan().SequenceEqual(data),
        "清扫时恰好达到超时时间的分片应保留至下一次清扫。");
    Verify(!reassembler.TryReceive(legacyFirst, 1, fragmentSize, 24, out _), "新一轮的第一片应开始组装。");
    Verify(!reassembler.TryReceive(legacyFirst, 2, fragmentSize, 24, out _), "另一来源应单独开始组装。");
    Verify(!reassembler.TryReceive(legacyFirst, 2, fragmentSize, 38, out _), "重复片应刷新所属消息的空闲计时。");
    reassembler.Cleanup(40);
    Verify(!reassembler.TryReceive(legacyLast, 1, fragmentSize, 41, out _), "过期的第一片应已清除。");
    Verify(reassembler.TryReceive(legacyLast, 2, fragmentSize, 41, out byte[]? refreshed) && refreshed.AsSpan().SequenceEqual(data),
        "仍有分片活动的消息应继续完成组装。");

    // 同一次清扫可能淘汰多个来源的过期消息，清扫期间不能修改字典枚举器。
    Verify(!reassembler.TryReceive(legacyFirst, 3, fragmentSize, 50, out _), "第三个来源应开始组装。");
    Verify(!reassembler.TryReceive(legacyFirst, 4, fragmentSize, 50, out _), "第四个来源应开始组装。");
    reassembler.Cleanup(66);
    Verify(!reassembler.TryReceive(legacyLast, 3, fragmentSize, 66, out _), "过期消息不应在清扫后恢复。");
    Verify(!reassembler.TryReceive(legacyLast, 4, fragmentSize, 66, out _), "多个过期消息都应在清扫后清除。");

    byte[] upperLayerPacket = new byte[fragmentSize * 3 + 123];
    new Random(3891).NextBytes(upperLayerPacket);
    upperLayerPacket[0] = 0x88;
    upperLayerPacket[1] = 17;
    using MemoryStream packetStream = new(upperLayerPacket);
    byte[] compressed = PacketPayloadCompression.Compress(packetStream);
    byte[][] compressedFrames = PacketFragmenter.Fragment(compressed, fragmentSize).ToArray();
    Verify(compressedFrames.Length == 4, "测试载荷的压缩结果应分为四片。");
    foreach (int index in new[] { 2, 0, 3 }) {
        Verify(!reassembler.TryReceive(compressedFrames[index], 1, fragmentSize, 42, out _), "分片不齐时不应交给上层解压。");
    }
    Verify(reassembler.TryReceive(compressedFrames[1], 1, fragmentSize, 42, out byte[]? assembled)
        && PacketPayloadCompression.Decompress(assembled).AsSpan().SequenceEqual(upperLayerPacket),
        "组包并解压后，游戏包标记、编号和载荷应完全恢复。");
    try {
        PacketPayloadCompression.Decompress(assembled!, new MemoryStream(), upperLayerPacket.Length - 1);
        throw new InvalidOperationException("超过解压上限的载荷不应继续写出。");
    }
    catch (InvalidDataException) {
    }
}

static void Verify(bool condition, string message) {
    if (!condition) {
        throw new InvalidOperationException(message);
    }
}

static void VerifyThrows<TException>(Action action, string message) where TException : Exception {
    try {
        action();
    }
    catch (TException) {
        return;
    }

    throw new InvalidOperationException(message);
}

static void VerifyRelayMessageCodec() {
    byte[] frame = RelayMessageCodec.EncodeFrame(RelayMessageType.DataToHost, [0x88, 0x01, 0x77]);
    Verify(RelayFrameCodec.TryReadFrame(frame, out RelayMessageType type, out ReadOnlySpan<byte> body)
        && type == RelayMessageType.DataToHost
        && body.SequenceEqual(new byte[] { 0x88, 0x01, 0x77 }), "无宿主中继帧编码未保留帧头和载荷。");

    byte[] roomCode = RelayMessageCodec.EncodeString("A41F", RelayMessageCodec.MaximumRoomCodeBytes);
    Verify(roomCode.AsSpan().SequenceEqual(Convert.FromHexString("050041343146")), "房间码编码未保留现有长度格式。");
    Verify(RelayMessageCodec.TryReadString(roomCode, out string decodedRoomCode, out int roomCodeBytes)
        && decodedRoomCode == "A41F"
        && roomCodeBytes == roomCode.Length, "房间码解码未恢复原字符串。");

    byte[] peerPayload = RelayMessageCodec.EncodePeerPayload(2, [0x88, 0x01, 0x77]);
    Verify(RelayMessageCodec.TryReadPeerPayload(peerPayload, out int connectionId, out ReadOnlySpan<byte> payload, out int peerBytes)
        && connectionId == 2
        && payload.SequenceEqual(new byte[] { 0x88, 0x01, 0x77 })
        && peerBytes == peerPayload.Length, "带连接编号的中继载荷未恢复。");

    Verify(!RelayMessageCodec.TryReadString(Convert.FromHexString("0200FF"), out _, out _), "无效 UTF-8 房间码不应被接受。");

    byte[] maximumPayload = new byte[RelayMessageCodec.MaximumPayloadLength];
    byte[] maximumEncodedPayload = RelayMessageCodec.EncodePayload(maximumPayload);
    Verify(
        RelayMessageCodec.TryReadPayload(maximumEncodedPayload, out ReadOnlySpan<byte> decodedMaximumPayload, out int maximumPayloadBytes)
            && decodedMaximumPayload.Length == maximumPayload.Length
            && maximumPayloadBytes == maximumEncodedPayload.Length,
        "最大中继载荷应能完整编码和解码。");
    VerifyThrows<ArgumentOutOfRangeException>(
        () => RelayMessageCodec.EncodePayload(new byte[RelayMessageCodec.MaximumPayloadLength + 1]),
        "超过最大中继载荷的帧应被拒绝。");
}
