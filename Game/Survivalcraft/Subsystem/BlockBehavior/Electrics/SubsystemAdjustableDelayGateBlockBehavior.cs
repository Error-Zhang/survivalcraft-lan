

namespace Game {
    [SubsystemTemplate("AdjustableDelayGateBlockBehavior")]
    public class SubsystemAdjustableDelayGateBlockBehavior : SubsystemBlockBehavior {
        public override bool OnEditInventoryItem(IInventory inventory, int slotIndex, ComponentPlayer componentPlayer) {
            long value = inventory.GetSlotValue(slotIndex);
            int count = inventory.GetSlotCount(slotIndex);
            int data = Terrain.ExtractData(value);
            int delay = AdjustableDelayGateBlock.GetDelay(data);
            DialogsManager.ShowDialog(
                componentPlayer.GuiWidget,
                new EditAdjustableDelayGateDialog(
                    delay,
                    delegate (int newDelay) {
                        int data2 = AdjustableDelayGateBlock.SetDelay(data, newDelay);
                        long num = Terrain.ReplaceData(value, data2);
                        if (!NetworkManager.IsClientRunning) {
                            inventory.RemoveSlotItems(slotIndex, count);
                            inventory.AddSlotItems(slotIndex, num, count);
                        }
                        ModsManager.HookAction("OnNetworkAdjustableDelayGateItemEdited", loader => loader.OnNetworkAdjustableDelayGateItemEdited(this, inventory.Id, slotIndex, newDelay));
                    }
                )
            );
            return true;
        }

        public override bool OnEditBlock(int x, int y, int z, long value, ComponentPlayer componentPlayer) {
            int data = Terrain.ExtractData(value);
            int delay = AdjustableDelayGateBlock.GetDelay(data);
            DialogsManager.ShowDialog(
                componentPlayer.GuiWidget,
                new EditAdjustableDelayGateDialog(
                    delay,
                    delegate (int newDelay) {
                        int num = AdjustableDelayGateBlock.SetDelay(data, newDelay);
                        if (num != data) {
                            int face = ((AdjustableDelayGateBlock)Registry.Blocks[Registry.BuiltIn.AdjustableDelayGate]).GetFace(value);
                            var cell = new CellFace(x, y, z, face);
                            if (!NetworkManager.IsClientRunning) {
                                long newValue = Terrain.ReplaceData(value, num);
                                SubsystemTerrain.ChangeCell(x, y, z, newValue);
                            }
                            ModsManager.HookAction("OnNetworkAdjustableDelayGateBlockEdited", loader => loader.OnNetworkAdjustableDelayGateBlockEdited(this, cell, newDelay));
                        }
                    }
                )
            );
            return true;
        }
    }
}



