using Survivalcraft.Transport;

namespace Game.Network;

public static class PacketManager {
    private static readonly Func<Packet>[] m_factories = new Func<Packet>[256];


    public static IEnumerable<byte[]> EncodePacket(Packet packet) =>
        PacketFragmenter.Fragment(PacketCodec.Encode(packet), GameRuntimeServices.Application.ServerRuntimeOptions.NetworkChunkSize);


    public static void Initialize() {
        Array.Clear(m_factories, 0, m_factories.Length);

        // Connect
        RegisterPacket<ConnectPacket>();
        RegisterPacket<IndexPacket>();
        RegisterPacket<LatencyProbePacket>();
        RegisterPacket<ProjectPacket>();
        RegisterPacket<StatePacket>();

        // Entity
        RegisterPacket<BodyCollisionPacket>();
        RegisterPacket<CreatureSoundPacket>();
        RegisterPacket<EntityLoadPacket>();
        RegisterPacket<EntityRemovePacket>();
        RegisterPacket<EntitySyncRequestPacket>();
        RegisterPacket<EntityBodyUpdatePacket>();

        // Health
        RegisterPacket<HealthSyncPacket>();
        RegisterPacket<InjureEventPacket>();
        RegisterPacket<InjureRequestPacket>();
        RegisterPacket<VitalStatSyncPacket>();
        RegisterPacket<DamageSyncPacket>();

        // Inventory
        RegisterPacket<ActiveSlotChangePacket>();
        RegisterPacket<ComponentFurnacePacket>();
        RegisterPacket<DisplayMessagePacket>();
        RegisterPacket<DispenserPacket>();
        RegisterPacket<DragDropItemPacket>();
        RegisterPacket<ClothingSyncPacket>();
        RegisterPacket<InventorySyncPacket>();
        RegisterPacket<MoveItemPacket>();
        RegisterPacket<OpenInventoryByIDPacket>();
        RegisterPacket<OpenInventoryByPointPacket>();
        RegisterPacket<PickableCreateListPacket>();
        RegisterPacket<PickableCreatePacket>();
        RegisterPacket<PickableDeleteListPacket>();
        RegisterPacket<PickableDeletePacket>();
        RegisterPacket<PickableRequestSyncPacket>();
        RegisterPacket<PickableSetFlyToPositionPacket>();
        RegisterPacket<PickableSyncListPacket>();
        RegisterPacket<PickableUpdatePacket>();
        RegisterPacket<FurnitureHammerPacket>();
        RegisterPacket<ReplySkinPacket>();
        RegisterPacket<RequestSkinPacket>();
        RegisterPacket<SetSlotItemPacket>();
        RegisterPacket<WhoHasSkinPacket>();
        RegisterPacket<WhoHasSkinReplyPacket>();

        // Logic
        RegisterPacket<AdjustableDelayGatePacket>();
        RegisterPacket<BatteryVoltagePacket>();
        RegisterPacket<ButtonVoltagePacket>();
        RegisterPacket<EditSignPacket>();
        RegisterPacket<MemoryBankDataPacket>();
        RegisterPacket<MovingBlockAddPacket>();
        RegisterPacket<MovingBlockRemovePacket>();
        RegisterPacket<PistonDataPacket>();
        RegisterPacket<SignBlockPacket>();
        RegisterPacket<SubsystemElectricityPacket>();
        RegisterPacket<SwitchVoltagePacket>();
        RegisterPacket<TruthTableDataPacket>();

        // Mechanics
        RegisterPacket<ComponentFluPacket>();
        RegisterPacket<ComponentMountPacket>();
        RegisterPacket<ComponentSicknessPacket>();
        RegisterPacket<CrossbowPullPacket>();
        RegisterPacket<EntityOnFirePacket>();
        RegisterPacket<ExplosionPacket>();
        RegisterPacket<FireBlockAddPacket>();
        RegisterPacket<FireBlockRemovePacket>();
        RegisterPacket<ProjectilePacket>();
        RegisterPacket<SleepRequestPacket>();
        RegisterPacket<SleepStatusPacket>();
        RegisterPacket<WakeupRequestPacket>();
        RegisterPacket<WakeupStatusPacket>();

        // Player
        RegisterPacket<PlayerAddExperiencePacket>();
        RegisterPacket<PlayerAddPacket>();
        RegisterPacket<PlayerAimPacket>();
        RegisterPacket<ChatMessagePacket>();
        RegisterPacket<PlayerBodyUpdatePacket>();
        RegisterPacket<PlayerBuglePacket>();
        RegisterPacket<PlayerCreatePacket>();
        RegisterPacket<PlayerCreativeFlyPacket>();
        RegisterPacket<PlayerDeletePacket>();
        RegisterPacket<PlayerDigPacket>();
        RegisterPacket<PlayerDigRequestPacket>();
        RegisterPacket<PlayerDigConfirmationPacket>();
        RegisterPacket<PlayerPlaceConfirmationPacket>();
        RegisterPacket<PlayerDropPacket>();
        RegisterPacket<PlayerDragDropPacket>();
        RegisterPacket<PlayerHitPacket>();
        RegisterPacket<PlayerInteractPacket>();
        RegisterPacket<PlayerPickBlockPacket>();
        RegisterPacket<PlayerEatPacket>();
        RegisterPacket<PlayerSprintPacket>();
        RegisterPacket<PlayerHammerChargePacket>();
        RegisterPacket<PlayerIntoPlayingPacket>();
        RegisterPacket<PlayerKnownPacket>();
        RegisterPacket<PlayerModifyPacket>();
        RegisterPacket<PlayerNoMsgAddPacket>();
        RegisterPacket<PlayerNoMsgRemovePacket>();
        RegisterPacket<PlayerPositionSetPacket>();
        RegisterPacket<PlayerRestartPacket>();
        RegisterPacket<PlayerStatSyncPacket>();
        RegisterPacket<HitValuePacket>();

        // Terrain
        RegisterPacket<SubsystemSkyPacket>();
        RegisterPacket<SubsystemTimePacket>();
        RegisterPacket<SubsystemWeatherPacket>();
        RegisterPacket<TerrainChangeCellListPacket>();
        RegisterPacket<TerrainSyncSectionListPacket>();
        RegisterPacket<TerrainSyncShaftsPacket>();
        RegisterPacket<TerrainViewDistancePacket>();

        RegisterPacket<CompatNetPacket>();
    }

    public static void RegisterPacket<T>() where T : Packet, new() {
        byte id = new T().ID;
        if (Interlocked.CompareExchange(ref m_factories[id], static () => new T(), null) != null) {
            throw new InvalidOperationException($"Duplicate packet ID: {id}");
        }
    }

    public static void UnRegisterPacket(byte id) {
        Volatile.Write(ref m_factories[id], null);
    }

    public static List<Packet> DecodePackets(byte[] payload) => PacketCodec.Decode(payload, m_factories);
}
