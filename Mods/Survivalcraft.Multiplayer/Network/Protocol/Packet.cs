namespace Game.Network;

public abstract class Packet {
    public abstract byte ID { get; }
    public abstract void Handle(bool isServer);
    public abstract void Serialize(PacketSerializer archive);

    public virtual byte Channel => NetworkChannels.Default;

    public ClientSession From { get; set; } = null;
    public ClientSession To { get; set; } = null;
    public ClientSession Except { get; set; } = null;
    public virtual NetworkState MinNeedState => NetworkState.NotConnected;
}
