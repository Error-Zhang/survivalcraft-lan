using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices.JavaScript;
using Engine;
using Engine.Browser;
using Game.Network;
using Survivalcraft.Transport;

namespace Game;

static class BrowserWebTransportClient {
    static readonly ConcurrentQueue<byte[]> s_receivedFrames = new();
    static readonly SemaphoreSlim s_sendGate = new(1, 1);
    static readonly TimeSpan s_idleTimeout = TimeSpan.FromSeconds(15);
    static readonly TimeSpan s_cleanupInterval = TimeSpan.FromSeconds(1);
    static JSObject s_connection;
    static ClientSession s_session;
    static PacketReassembler<byte> s_reassembler;
    static bool s_connected;
    static bool s_stopping;

    public static void Register() {
        BrowserInterop.WebTransportFrameReceived += OnFrame;
        BrowserInterop.WebTransportClosed += OnClosed;
        NetworkManager.UpdateAction = Update;
        NetworkManager.StopAction = Stop;
        NetworkManager.IsClientRunningFunc = () => s_connected;
        NetworkManager.MySessionFunc = () => s_connected ? s_session : null;
        NetworkManager.ResolveRelayJoinInfoAsyncFunc = CenterServerClient.ResolveRelayJoinInfoAsync;
        NetworkManager.ConnectRelayAction = (endPoint, roomCode) => {
            _ = ConnectAsync(roomCode);
        };
        NetworkManager.QueueAction = Queue;
    }

    static async Task ConnectAsync(string roomCode) {
        Stop();
        if (string.IsNullOrWhiteSpace(roomCode)) {
            return;
        }

        string baseUrl = BrowserInterop.GetWebTransportGatewayUrl();
        string separator = baseUrl.Contains('?') ? "&" : "?";
        string url = $"{baseUrl}{separator}room={Uri.EscapeDataString(roomCode.Trim().ToUpperInvariant())}";
        s_session = new ClientSession {
            PlayerIndex = -1,
            NetworkGuid = Guid.TryParse(SettingsManager.OnlineAccessToken, out Guid token) ? token : Guid.NewGuid(),
            NetworkState = NetworkState.NotConnected
        };
        s_reassembler = new PacketReassembler<byte>(s_idleTimeout, s_cleanupInterval);
        s_stopping = false;
        try {
            s_connection = await BrowserInterop.OpenWebTransport(url);
            s_connected = true;
            Queue(new ConnectPacket(s_session.NetworkGuid));
        }
        catch (Exception error) {
            Log.Warning($"WebTransport 连接失败：{error.Message}");
            Stop();
        }
    }

    static void Queue(Packet packet) {
        if (!s_connected || s_connection == null || s_stopping) {
            return;
        }
        _ = SendAsync(packet);
    }

    static async Task SendAsync(Packet packet) {
        await s_sendGate.WaitAsync();
        try {
            foreach (byte[] frame in PacketManager.EncodePacket(packet)) {
                if (!s_connected || s_connection == null || s_stopping) {
                    return;
                }
                await BrowserInterop.SendWebTransport(s_connection, frame);
            }
        }
        catch (Exception error) {
            Log.Warning($"WebTransport 发送失败：{error.Message}");
            Stop();
        }
        finally {
            s_sendGate.Release();
        }
    }

    static void Update() {
        if (!s_connected || s_reassembler == null) {
            return;
        }

        while (s_receivedFrames.TryDequeue(out byte[] frame)) {
            if (!s_reassembler.TryReceive(frame, 0, SettingsManager.NetworkChunkSize, CurrentTime, out byte[] payload)) {
                continue;
            }
            foreach (Packet packet in PacketManager.DecodePackets(payload)) {
                if (!ReferenceEquals(NetworkManager.MySession, s_session)) {
                    return;
                }
                packet.From = s_session;
                packet.Handle(false);
            }
        }
        s_reassembler.Cleanup(CurrentTime);
    }

    static void OnFrame(byte[] frame) {
        if (s_connected) {
            s_receivedFrames.Enqueue(frame);
        }
    }

    static void OnClosed(string reason) {
        if (!s_connected || s_stopping) {
            return;
        }
        Log.Warning($"WebTransport 连接断开：{reason}");
        Stop();
    }

    public static void Stop() {
        if (s_stopping) {
            return;
        }
        s_stopping = true;
        s_connected = false;
        s_session = null;
        s_reassembler = null;
        while (s_receivedFrames.TryDequeue(out _)) {
        }
        JSObject connection = s_connection;
        s_connection = null;
        if (connection != null) {
            _ = CloseConnectionAsync(connection);
        }
        s_stopping = false;
    }

    static async Task CloseConnectionAsync(JSObject connection) {
        try {
            await BrowserInterop.CloseWebTransport(connection);
        }
        finally {
            connection.Dispose();
        }
    }

    static double CurrentTime => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
}
