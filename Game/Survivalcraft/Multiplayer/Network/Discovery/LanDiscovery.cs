using System.Globalization;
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
    private IReadOnlyList<LanRoomInfo> m_roomSnapshot;
    private CultureInfo m_snapshotCulture;

    public LanDiscovery() => m_createAdvertisement = CreateAdvertisement;

    public IReadOnlyList<LanRoomInfo> Rooms {
        get {
            if (m_rooms.Count == 0) {
                return Array.Empty<LanRoomInfo>();
            }
            CultureInfo culture = CultureInfo.CurrentCulture;
            if (m_roomSnapshot == null || !Equals(m_snapshotCulture, culture)) {
                m_snapshotCulture = culture;
                m_roomSnapshot = Array.AsReadOnly(m_rooms.Values.Select(entry => entry.Room)
                    .OrderBy(room => room.WorldName, StringComparer.Create(culture, ignoreCase: false))
                    .ThenBy(room => room.Id)
                    .ToArray());
            }
            return m_roomSnapshot;
        }
    }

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
        m_roomSnapshot = null;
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
            m_roomId, server.Port, Limit(gameInfo.WorldSettings.Identity.Name), Limit(host.Name),
            1 + NetworkManager.ServerSessions.Count(session => session.NetworkState == NetworkState.Playing),
            gameInfo.WorldSettings.SessionRules.MaxOnlinePlayerCount);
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
            RecordAdvertisement(reply.Advertisement, reply.Address, now);
        }
        replies.Clear();
        ExpireRooms(now);
    }

    internal void ExpireRooms(double now) {
        foreach (Guid roomId in m_rooms.Where(pair => now - pair.Value.LastSeen > RoomTimeout).Select(pair => pair.Key).ToArray()) {
            if (m_rooms.Remove(roomId)) {
                m_roomSnapshot = null;
            }
        }
    }

    internal void RecordAdvertisement(LanAdvertisement info, IPAddress address, double now) {
        bool exists = m_rooms.TryGetValue(info.Id, out var previous);
        if (!exists && m_rooms.Count >= MaxRooms) {
            return;
        }
        IPEndPoint endPoint = new(address, info.Port);
        if (exists
            && IPAddress.IsLoopback(previous.Room.EndPoint.Address) && !IPAddress.IsLoopback(address)
            && now - previous.LastSeen < RoomTimeout) {
            endPoint = previous.Room.EndPoint;
        }
        LanRoomInfo room = new(info.Id, endPoint, Limit(info.WorldName), Limit(info.HostName), info.PlayerCount, info.Capacity);
        if (room == previous.Room) {
            m_rooms[info.Id] = (previous.Room, now);
            return;
        }
        m_rooms[info.Id] = (room, now);
        m_roomSnapshot = null;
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
