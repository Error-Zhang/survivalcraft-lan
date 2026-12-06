using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Engine;
using Survivalcraft.Transport.Discovery;

namespace Game.Network;

internal sealed class LanDiscovery {
    private const int MaxRooms = 64;
    private const double ProbeInterval = 1.5;
    private const double RoomTimeout = 5;

    private readonly Dictionary<Guid, (LanRoomInfo Room, double LastSeen)> m_rooms = new();
    private readonly LanDiscoveryTransport m_transport = new();
    private readonly LanDiscoveryReply[] m_replies = new LanDiscoveryReply[LanDiscoveryTransport.MaxPacketsPerUpdate];
    private readonly Func<LanAdvertisement> m_createAdvertisement;
    private Guid m_roomId;
    private double m_nextProbe;

    public LanDiscovery() => m_createAdvertisement = CreateAdvertisement;

    public IReadOnlyList<LanRoomInfo> Rooms => m_rooms.Values.Select(entry => entry.Room)
        .OrderBy(room => room.WorldName, StringComparer.CurrentCulture)
        .ThenBy(room => room.Id)
        .ToArray();

    public void StartHosting() {
        try {
            m_transport.StartHosting();
            m_roomId = Guid.NewGuid();
        }
        catch (SocketException ex) {
            Log.Warning($"LAN discovery listener could not start: {ex.Message}");
        }
    }

    public void StopHosting() => m_transport.StopHosting();

    public void StartBrowsing() {
        StopBrowsing();
        try {
            m_transport.StartBrowsing();
            m_nextProbe = 0;
        }
        catch (SocketException ex) {
            Log.Warning($"LAN discovery could not start: {ex.Message}");
        }
    }

    public void StopBrowsing() {
        m_transport.StopBrowsing();
        m_rooms.Clear();
    }

    public void Update() {
        try {
            m_transport.ReplyToProbes(m_createAdvertisement);
        }
        catch (SocketException ex) {
            Log.Warning($"LAN discovery reply failed: {ex.Message}");
        }
        if (m_transport.IsBrowsing) {
            UpdateBrowser();
        }
    }

    private LanAdvertisement CreateAdvertisement() {
        if (NetworkManager.NetworkServer is not NetworkServer { IsRunning: true } server) {
            return null;
        }
        SubsystemGameInfo gameInfo = GameManager.Project?.FindSubsystem<SubsystemGameInfo>();
        SubsystemPlayers players = GameManager.Project?.FindSubsystem<SubsystemPlayers>();
        PlayerData host = players?.PlayersData.FirstOrDefault(player => player.IsMainPlayer && player.ComponentPlayer != null);
        if (gameInfo == null || host == null) {
            return null;
        }
        return new LanAdvertisement(
            m_roomId, server.Port, Limit(gameInfo.WorldSettings.Name), Limit(host.Name),
            1 + NetworkManager.ServerSessions.Count(session => session.NetworkState == NetworkState.Playing),
            gameInfo.WorldSettings.MaxOnlinePlayerCount);
    }

    private void UpdateBrowser() {
        double now = Time.RealTime;
        if (now >= m_nextProbe) {
            m_nextProbe = now + ProbeInterval;
            m_transport.SendProbe(IPAddress.Loopback);
            m_transport.SendProbe(IPAddress.Broadcast);
        }
        Span<LanDiscoveryReply> replies = m_replies.AsSpan(0, m_transport.ReadAdvertisements(m_replies));
        foreach (LanDiscoveryReply reply in replies) {
            AddRoom(reply.Advertisement, reply.Address, now);
        }
        replies.Clear();
        foreach (var entry in m_rooms) {
            if (now - entry.Value.LastSeen > RoomTimeout) {
                m_rooms.Remove(entry.Key);
            }
        }
    }

    private void AddRoom(LanAdvertisement info, IPAddress address, double now) {
        if (m_rooms.Count >= MaxRooms && !m_rooms.ContainsKey(info.Id)) {
            return;
        }
        IPEndPoint endPoint = new(address, info.Port);
        if (m_rooms.TryGetValue(info.Id, out var previous)
            && IPAddress.IsLoopback(previous.Room.EndPoint.Address) && !IPAddress.IsLoopback(address)
            && now - previous.LastSeen < RoomTimeout) {
            endPoint = previous.Room.EndPoint;
        }
        m_rooms[info.Id] = (new LanRoomInfo(info.Id, endPoint, Limit(info.WorldName), Limit(info.HostName), info.PlayerCount, info.Capacity), now);
    }

    private static string Limit(string text) {
        text = string.Concat((text ?? string.Empty).Where(c => !char.IsControl(c)));
        return text.Length > 48 ? text[..48] : text;
    }

    public static string GetLocalAddress(int port) {
        IPAddress first = null;
        try {
            foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces()) {
                if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) {
                    continue;
                }
                IPInterfaceProperties properties = adapter.GetIPProperties();
                foreach (UnicastIPAddressInformation entry in properties.UnicastAddresses) {
                    IPAddress address = entry.Address;
                    if (address.AddressFamily != AddressFamily.InterNetwork || address.GetAddressBytes() is [169, 254, ..]) {
                        continue;
                    }
                    first ??= address;
                    if (properties.GatewayAddresses.Any(gateway => gateway.Address.AddressFamily == AddressFamily.InterNetwork)) {
                        return new IPEndPoint(address, port).ToString();
                    }
                }
            }
        }
        catch (NetworkInformationException ex) {
            Log.Warning($"Could not enumerate local addresses: {ex.Message}");
        }
        return new IPEndPoint(first ?? IPAddress.Loopback, port).ToString();
    }
}
