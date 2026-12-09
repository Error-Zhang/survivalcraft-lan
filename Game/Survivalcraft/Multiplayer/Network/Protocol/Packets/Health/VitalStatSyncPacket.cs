

namespace Game.Network;

public class VitalStatSyncPacket : Packet {
    public override byte ID => (byte)PacketType.VitalStatSync;
    public override NetworkState MinNeedState => NetworkState.Playing;
    public int m_entityId;
    public float Food = default;
    public float Water = default;
    public float Stamina = default;
    public float Sleep = default;
    public float Wetness = default;
    public float Temperature = default;
    public float Nutrition = default;
    public float Salt = default;
    public float Insomnia = default;
    public float Spirit = default;
    public float Sanity = default;

    public VitalStatSyncPacket() { }

    public VitalStatSyncPacket(ComponentVitalStats vitalStats) {
        m_entityId = vitalStats.Entity.Id;
        Food = vitalStats.Food;
        Water = vitalStats.Water;
        Sleep = vitalStats.Sleep;
        Stamina = vitalStats.Stamina;
        Wetness = vitalStats.Wetness;
        Temperature = vitalStats.Temperature;
        Nutrition = vitalStats.Nutrition;
        Salt = vitalStats.Salt;
        Insomnia = vitalStats.Insomnia;
        Spirit = vitalStats.Spirit;
        Sanity = vitalStats.Sanity;
    }

    public override void Serialize(PacketSerializer archive) {
        archive.Value(ref m_entityId);
        archive.Value(ref Food);
        archive.Value(ref Water);
        archive.Value(ref Sleep);
        archive.Value(ref Wetness);
        archive.Value(ref Temperature);
        archive.Value(ref Stamina);
        archive.Value(ref Nutrition);
        archive.Value(ref Salt);
        archive.Value(ref Insomnia);
        archive.Value(ref Spirit);
        archive.Value(ref Sanity);
    }

    public override void Handle(bool isServer) {
        if (isServer) {
            return;
        }
        GameManager.Project.FindEntity(m_entityId, entity => {
            var vitalStats = entity.FindComponent<ComponentVitalStats>();
            if (vitalStats != null) {
                ComponentPlayer player = entity.FindComponent<ComponentPlayer>();
                if (player?.PlayerData != null
                    && PlayerPacketBase.ShouldApplyVitalStatsSync?.Invoke(player.PlayerData.PlayerIndex) == false) {
                    return;
                }
                vitalStats.Food = Food;
                vitalStats.Water = Water;
                vitalStats.Sleep = Sleep;
                vitalStats.Wetness = Wetness;
                vitalStats.Temperature = Temperature;
                vitalStats.Stamina = Stamina;
                vitalStats.Nutrition = Nutrition;
                vitalStats.Salt = Salt;
                vitalStats.Insomnia = Insomnia;
                vitalStats.Spirit = Spirit;
                vitalStats.Sanity = Sanity;
            }
        });
    }
}

