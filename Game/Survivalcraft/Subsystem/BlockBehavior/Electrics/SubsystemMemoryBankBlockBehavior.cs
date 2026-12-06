using Engine;


namespace Game {
    [SubsystemTemplate("MemoryBankBlockBehavior")]
    public class SubsystemMemoryBankBlockBehavior : SubsystemEditableItemBehavior<MemoryBankData> {
        public static string fName = "MemoryBankBlockBehavior";

        public SubsystemMemoryBankBlockBehavior() : base(186) { }

        public override bool OnEditInventoryItem(IInventory inventory, int slotIndex, ComponentPlayer componentPlayer) {
            if (componentPlayer.DragHostWidget.IsDragInProgress) {
                return false;
            }
            long value = inventory.GetSlotValue(slotIndex);
            int count = inventory.GetSlotCount(slotIndex);
            int id = Terrain.ExtractData(value);
            MemoryBankData memoryBankData = GetItemData(id);
            memoryBankData = memoryBankData != null ? (MemoryBankData)memoryBankData.Copy() : new MemoryBankData();
            if (SettingsManager.UsePrimaryMemoryBank) {
                DialogsManager.ShowDialog(
                    componentPlayer.GuiWidget,
                    new EditMemoryBankDialog(
                        memoryBankData,
                        () => {
                            if (!NetworkManager.IsClientRunning) {
                                int data = StoreItemDataAtUniqueId(memoryBankData);
                                long value2 = Terrain.ReplaceData(value, data);
                                inventory.RemoveSlotItems(slotIndex, count);
                                inventory.AddSlotItems(slotIndex, value2, count);
                            }
                            ModsManager.HookAction("OnNetworkMemoryBankItemEdited", loader => loader.OnNetworkMemoryBankItemEdited(this, inventory.Id, slotIndex, memoryBankData));
                        }
                    )
                );
            }
            else {
                DialogsManager.ShowDialog(
                    componentPlayer.GuiWidget,
                    new EditMemoryBankDialogAPI(
                        memoryBankData,
                        delegate {
                            int data = StoreItemDataAtUniqueId(memoryBankData);
                            long value2 = Terrain.ReplaceData(value, data);
                            inventory.RemoveSlotItems(slotIndex, count);
                            inventory.AddSlotItems(slotIndex, value2, count);
                        }
                    )
                );
            }
            return true;
        }

        public override bool OnEditBlock(int x, int y, int z, long value, ComponentPlayer componentPlayer) {
            MemoryBankData memoryBankData = GetBlockData(new Point3(x, y, z)) ?? new MemoryBankData();
            if (SettingsManager.UsePrimaryMemoryBank) {
                DialogsManager.ShowDialog(
                    componentPlayer.GuiWidget,
                    new EditMemoryBankDialog(
                        memoryBankData,
                        () => {
                            int face = ((MemoryBankBlock)Registry.Blocks[Registry.BuiltIn.MemoryBank]).GetFace(value);
                            var cell = new CellFace(x, y, z, face);
                            if (!NetworkManager.IsClientRunning) {
                                SetBlockData(new Point3(x, y, z), memoryBankData);
                                SubsystemElectricity subsystemElectricity = SubsystemTerrain.Project.FindSubsystem<SubsystemElectricity>(true);
                                ElectricElement electricElement = subsystemElectricity.GetElectricElement(x, y, z, face);
                                if (electricElement != null) {
                                    subsystemElectricity.QueueElectricElementForSimulation(electricElement, subsystemElectricity.CircuitStep + 1);
                                }
                            }
                            ModsManager.HookAction("OnNetworkMemoryBankBlockEdited", loader => loader.OnNetworkMemoryBankBlockEdited(this, cell, memoryBankData));
                        }
                    )
                );
            }
            else {
                DialogsManager.ShowDialog(
                    componentPlayer.GuiWidget,
                    new EditMemoryBankDialogAPI(
                        memoryBankData,
                        delegate {
                            SetBlockData(new Point3(x, y, z), memoryBankData);
                            int face = ((MemoryBankBlock)Registry.Blocks[Registry.BuiltIn.MemoryBank]).GetFace(value);
                            SubsystemElectricity subsystemElectricity = SubsystemTerrain.Project.FindSubsystem<SubsystemElectricity>(true);
                            ElectricElement electricElement = subsystemElectricity.GetElectricElement(x, y, z, face);
                            if (electricElement != null) {
                                subsystemElectricity.QueueElectricElementForSimulation(electricElement, subsystemElectricity.CircuitStep + 1);
                            }
                        }
                    )
                );
            }
            return true;
        }
    }
}


