using Game;
using Game.Network;

namespace Survivalcraft.Multiplayer;

internal sealed partial class NetworkGameplayHooks {
    static void TickInteractionConfirmations() {
        NetworkDigConfirmationRuntime.Tick();
        NetworkPlaceConfirmationRuntime.Tick();
    }

    static void ResetInteractionConfirmations() {
        NetworkDigConfirmationRuntime.Reset();
        NetworkPlaceConfirmationRuntime.Reset();
    }

    public override void OnMinerDig(ComponentMiner miner, TerrainRaycastResult raycastResult, ref float digProgress, out bool digged) {
        digged = false;
        NetworkDigConfirmationRuntime.ObserveMinerDig(miner, raycastResult);
    }

    public override void OnBlockDug(
        ComponentMiner componentMiner,
        BlockPlacementData digValue,
        long cellValue,
        ref int durabilityReduction,
        ref bool mute,
        ref int playerDataDugAdd
    ) {
        NetworkDigConfirmationRuntime.ObserveBlockDug(componentMiner, digValue, cellValue);
    }

    public override void OnNetworkPlayerDig(ComponentPlayer player) {
        NetworkDigConfirmationRuntime.ObserveLocalDigEvent(player.ComponentMiner, player.digEvent.digEvent);
        NetworkManager.Queue(new PlayerDigPacket(player));
    }

    public override void OnNetworkPlayerInteract(ComponentPlayer player) {
        ComponentPlayer.InteractEventItem interaction = player.interactEvent;
        if (PlayerInteractPacket.HasAction(interaction.interactEvent, interaction.action)) {
            NetworkManager.Queue(new PlayerInteractPacket(player));
        }
    }

    public override void OnNetworkPlayerPlace(
        ComponentPlayer player,
        ComponentPlayer.InteractEventItem interactEvent,
        bool placed
    ) {
        NetworkPlaceConfirmationRuntime.ObserveServerPlacement(player, interactEvent, placed);
    }
}
