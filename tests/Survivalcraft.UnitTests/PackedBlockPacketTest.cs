using System.Reflection;
using Engine;
using Engine.Voxels;
using Game;
using Game.Network;
using Survivalcraft.Multiplayer;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class PackedBlockPacketTest {
    static readonly long s_packedValue = Terrain.MakeBlockValue(VoxelValue.MaximumBlockId, VoxelValue.MaximumLight, VoxelValue.MaximumData);

    [Fact]
    public void TerrainChangeBatchPreservesHighBitsAndCoordinates() {
        TerrainChangeCellListPacket sent = new([new CellChange { X = -128, Y = 240, Z = 65536, Value = s_packedValue }]);

        CellChange received = Assert.Single(RoundTrip(sent).cellChanges);

        Assert.Equal(new Point3(-128, 240, 65536), new Point3(received.X, received.Y, received.Z));
        Assert.Equal(s_packedValue, received.Value);
    }

    [Fact]
    public void TerrainChangesPendingAtHostDisconnectAreDiscardedBeforeTheNextFlush() {
        Func<bool> previousHost = NetworkManager.IsServerRunningFunc;
        Action<Packet> previousQueue = NetworkManager.QueueAction;
        bool hosting = true;
        List<object> queued = [];
        TerrainChangeBatchRuntime.Clear();
        try {
            NetworkManager.IsServerRunningFunc = () => hosting;
            NetworkManager.QueueAction = queued.Add;
            TerrainChangeBatchRuntime.Enqueue(4, 5, 6, s_packedValue);

            hosting = false;
            NetworkGameplayHooks.FlushTerrainChanges();
            hosting = true;
            NetworkGameplayHooks.FlushTerrainChanges();
            Assert.Empty(queued);

            TerrainChangeBatchRuntime.Enqueue(7, 8, 9, s_packedValue);
            NetworkGameplayHooks.FlushTerrainChanges();
            TerrainChangeCellListPacket packet = Assert.IsType<TerrainChangeCellListPacket>(Assert.Single(queued));
            CellChange change = Assert.Single(packet.cellChanges);
            Assert.Equal(new Point3(7, 8, 9), new Point3(change.X, change.Y, change.Z));
            Assert.Equal(s_packedValue, change.Value);
        }
        finally {
            TerrainChangeBatchRuntime.Clear();
            NetworkManager.IsServerRunningFunc = previousHost;
            NetworkManager.QueueAction = previousQueue;
        }
    }

    [Fact]
    public void TerrainChangeBatchBuildsPacketsWithoutChangingTheCoalescedCells() {
        Func<bool> previousHost = NetworkManager.IsServerRunningFunc;
        Action<Packet> previousQueue = NetworkManager.QueueAction;
        List<object> queued = [];
        try {
            NetworkManager.IsServerRunningFunc = () => true;
            NetworkManager.QueueAction = queued.Add;
            TerrainChangeBatchRuntime.Clear();
            for (int index = 0; index < TerrainChangeCellListPacket.MaximumCellChanges + 1; index++) {
                TerrainChangeBatchRuntime.Enqueue(index, 2, 3, index);
            }
            TerrainChangeBatchRuntime.Enqueue(0, 2, 3, s_packedValue);

            NetworkGameplayHooks.FlushTerrainChanges();

            TerrainChangeCellListPacket[] packets = queued.Cast<TerrainChangeCellListPacket>().ToArray();
            Assert.Equal(2, packets.Length);
            Assert.Equal(TerrainChangeCellListPacket.MaximumCellChanges + 1,
                packets.Sum(packet => packet.cellChanges.Count));
            Assert.Contains(packets.SelectMany(packet => packet.cellChanges), change =>
                change.X == 0 && change.Y == 2 && change.Z == 3 && change.Value == s_packedValue);
        }
        finally {
            TerrainChangeBatchRuntime.Clear();
            NetworkManager.IsServerRunningFunc = previousHost;
            NetworkManager.QueueAction = previousQueue;
        }
    }

    [Fact]
    public void TerrainChangesQueuedDuringSendAreDeferredToTheNextFlush() {
        Func<bool> previousHost = NetworkManager.IsServerRunningFunc;
        Action<Packet> previousQueue = NetworkManager.QueueAction;
        List<object> queued = [];
        bool queuedDuringSend = false;
        try {
            NetworkManager.IsServerRunningFunc = () => true;
            NetworkManager.QueueAction = packet => {
                queued.Add(packet);
                if (!queuedDuringSend) {
                    queuedDuringSend = true;
                    TerrainChangeBatchRuntime.Enqueue(999, 2, 3, s_packedValue);
                }
            };
            TerrainChangeBatchRuntime.Clear();
            for (int index = 0; index < TerrainChangeCellListPacket.MaximumCellChanges; index++) {
                TerrainChangeBatchRuntime.Enqueue(index, 2, 3, index);
            }

            NetworkGameplayHooks.FlushTerrainChanges();
            Assert.Single(queued);
            NetworkGameplayHooks.FlushTerrainChanges();

            TerrainChangeCellListPacket packet = Assert.IsType<TerrainChangeCellListPacket>(Assert.Single(queued.Skip(1)));
            Assert.Equal(s_packedValue, Assert.Single(packet.cellChanges).Value);
        }
        finally {
            TerrainChangeBatchRuntime.Clear();
            NetworkManager.IsServerRunningFunc = previousHost;
            NetworkManager.QueueAction = previousQueue;
        }
    }

    [Fact]
    public void InventorySlotPreservesHighBitsAndCount() {
        SetSlotItemPacket sent = new() { m_inventoryId = 39, m_slotIndex = 8, m_value = s_packedValue, m_count = 17 };

        SetSlotItemPacket received = RoundTrip(sent);

        Assert.Equal(39, received.m_inventoryId);
        Assert.Equal(8, received.m_slotIndex);
        Assert.Equal(s_packedValue, received.m_value);
        Assert.Equal(17, received.m_count);
    }

    [Fact]
    public void RemovingSyncedDropReleasesItsOriginalDrawDemandAndId() {
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((4095, new DrawDemandBlock()));
        SubsystemPickables pickables = new();
        Pickable pickable = new() { Id = 1, Count = 1, Value = s_packedValue, CreationTime = 1 };
        pickables.AddPickable(pickable);
        var ledgerField = typeof(SubsystemPickables).GetField("m_blockDemandLedger", BindingFlags.Instance | BindingFlags.NonPublic);
        BlockDrawDemandLedger ledger = Assert.IsType<BlockDrawDemandLedger>(ledgerField!.GetValue(pickables));
        Assert.NotEmpty(ledger.Demand);

        int notifications = 0;
        pickables.PickableRemoved += _ => notifications++;
        pickable.Value = Terrain.MakeBlockValue(4094);
        PickablePacketHelpers.RemovePickable(pickables, 1, playSound: false);
        PickablePacketHelpers.RemovePickable(pickables, 1, playSound: false);

        Assert.Empty(ledger.Demand);
        Assert.Empty(pickables.Pickables);
        Assert.Equal(1, pickables.FindAvailableId());
        Assert.Equal(1, notifications);
    }

    [Fact]
    public void SectionSnapshotPreservesHeightLightAndExplicitAir() {
        Point3 firstPosition = new(-3, 10, 7);
        Point3 secondPosition = new(-3, 11, 7);
        VoxelChunk contents = new(firstPosition);
        VoxelChunk air = new(secondPosition);
        VoxelValue value = VoxelValue.FromPacked((ulong)s_packedValue);
        contents.SetCell(0, value);
        contents.SetCell(VoxelChunk.CellCount - 1, value);
        int[] shafts = new int[TerrainSyncSectionListPacket.ShaftCount];
        shafts[0] = 0x12345678;
        shafts[^1] = unchecked((int)0x87654321);
        TerrainSyncSectionListPacket sent = new([new(firstPosition, contents, shafts), new(secondPosition, null, shafts)]);
        TerrainSyncSectionListPacket explicitAir = new([new(firstPosition, contents, shafts), new(secondPosition, air, shafts)]);

        TerrainSyncSectionListPacket decoded = RoundTrip(sent);

        Assert.Equal(Write(sent), Write(explicitAir));

        Assert.Collection(
            decoded.Sections,
            snapshot => {
                Assert.Equal(firstPosition, snapshot.Coordinates);
                Assert.Equal(value, snapshot.Voxels.GetCell(0));
                Assert.Equal(value, snapshot.Voxels.GetCell(VoxelChunk.CellCount - 1));
                Assert.Equal(shafts, snapshot.Shafts.ToArray());
            },
            snapshot => {
                Assert.Equal(secondPosition, snapshot.Coordinates);
                Assert.Null(snapshot.Voxels);
                Assert.Equal(shafts, snapshot.Shafts.ToArray());
            });
    }

    [Fact]
    public void TerrainViewDistanceCarriesAllThreeCoordinatesOnTheTerrainChannel() {
        TerrainViewDistancePacket sent = new() {
            Center = new Vector3(-32.5f, 143.25f, 192.75f),
            VisibilityDistance = 65,
            ContentDistance = 70
        };

        TerrainViewDistancePacket decoded = RoundTrip(sent);

        Assert.Equal(sent.Center, decoded.Center);
        Assert.Equal(sent.VisibilityDistance, decoded.VisibilityDistance);
        Assert.Equal(sent.ContentDistance, decoded.ContentDistance);
        Assert.Equal(NetworkChannels.Terrain, decoded.Channel);
    }

    static byte[] Write(Packet packet) {
        using PacketStreamWriter writer = new();
        packet.Serialize(new PacketSerializer(writer));
        return writer.Data();
    }

    static T RoundTrip<T>(T sent) where T : Packet, new() {
        using PacketStreamReader reader = new(Write(sent));
        T decoded = new();
        decoded.Serialize(new PacketSerializer(reader));
        return decoded;
    }

    sealed class DrawDemandBlock : CubeBlock {
        public override BlockDrawDemand GetDrawDemand(long value, SubsystemTerrain subsystemTerrain) => BlockDrawDemand.Cube;
    }
}
