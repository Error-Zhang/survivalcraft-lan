using Engine;

namespace Game.Gameplay {
    internal sealed class MinerBlockActions(ComponentMiner miner) {
        internal bool Aim(Ray3 ray, AimState state) {
            long value = miner.ActiveBlockValue;
            int contents = Terrain.ExtractContents(value);
            Block block = miner.RuntimeServices.BlockRegistry.Blocks[contents];
            if (!block.IsAimable_(value)) {
                return false;
            }
            if (!miner.IsLevelSufficientForTool(value)) {
                miner.ComponentPlayer?.ComponentGui.DisplaySmallMessage(
                    string.Format(
                        LanguageControl.Get(ComponentMiner.fName, 1),
                        block.GetPlayerLevelRequired(value),
                        block.GetDisplayName(miner.m_subsystemTerrain, value)
                    ),
                    Color.White,
                    true,
                    true
                );
                miner.Poke(false);
                return true;
            }
            foreach (SubsystemBlockBehavior behavior in miner.m_subsystemBlockBehaviors.GetBlockBehaviors(contents)) {
                if (behavior.OnAim(ray, miner, state)) {
                    return true;
                }
            }
            return false;
        }

        internal bool DigAtCell(CellFace cellFace, long newValue) {
            miner.m_lastDigFrameIndex = Time.FrameIndex;
            long cellValue = miner.m_subsystemTerrain.Terrain.GetCellValue(cellFace.X, cellFace.Y, cellFace.Z);
            int cellContents = Terrain.ExtractContents(cellValue);
            if (cellContents == BuiltInBlocks.Air) {
                return false;
            }

            long activeBlockValue = miner.ActiveBlockValue;
            Block activeBlock = miner.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(activeBlockValue)];
            if (!miner.IsLevelSufficientForTool(activeBlockValue)) {
                return false;
            }

            miner.DigCellFace = null;
            BlockPlacementData digValue = new() {
                CellFace = cellFace,
                Value = newValue
            };
            return CompleteDig(cellFace, cellValue, digValue, activeBlock.GetToolLevel(activeBlockValue));
        }

        internal bool CompleteDig(CellFace hitFace, long cellValue, BlockPlacementData digValue, int toolLevel) {
            Point3 target = digValue.CellFace.Point;
            long? expected = target == hitFace.Point ? cellValue : null;
            if (!miner.m_subsystemTerrain.TryDestroyCell(toolLevel, target, digValue.Value, noDrop: false, noParticleSystem: false,
                expectedValue: expected)) {
                return false;
            }

            int durabilityReduction = 1;
            int playerDataAdd = 1;
            bool muted = false;
            ModsManager.HookAction(
                "OnBlockDug",
                modLoader => {
                    bool mute = false;
                    modLoader.OnBlockDug(miner, digValue, cellValue, ref durabilityReduction, ref mute, ref playerDataAdd);
                    muted |= mute;
                    return false;
                }
            );
            if (!muted) {
                miner.m_subsystemSoundMaterials.PlayImpactSound(cellValue, new Vector3(hitFace.X, hitFace.Y, hitFace.Z), 2f);
            }
            miner.DamageActiveTool(durabilityReduction);
            if (miner.ComponentCreature.PlayerStats != null) {
                miner.ComponentCreature.PlayerStats.BlocksDug += playerDataAdd;
            }
            return true;
        }

        internal bool Place(TerrainRaycastResult raycastResult, long value) {
            int contents = Terrain.ExtractContents(value);
            Block block = miner.RuntimeServices.BlockRegistry.Blocks[contents];
            if (block.IsPlaceable_(value)) {
                BlockPlacementData placementData = block.GetPlacementValue(miner.m_subsystemTerrain, miner, value, raycastResult);
                if (placementData.Value != 0) {
                    Point3 point = CellFace.FaceToPoint3(placementData.CellFace.Face);
                    int x = placementData.CellFace.X + point.X;
                    int y = placementData.CellFace.Y + point.Y;
                    int z = placementData.CellFace.Z + point.Z;
                    bool placed = false;
                    bool placementNotAllowed_ = false;
                    ModsManager.HookAction(
                        "BeforeMinerPlace",
                        loader => {
                            // ReSharper disable AccessToModifiedClosure
                            loader.BeforeMinerPlace(
                                miner,
                                raycastResult,
                                x,
                                y,
                                z,
                                placementData,
                                out bool placementNotAllowed
                            );
                            // ReSharper restore AccessToModifiedClosure
                            placementNotAllowed_ |= placementNotAllowed;
                            return false;
                        }
                    );
                    if (placementNotAllowed_) {
                        return false;
                    }
                    ModsManager.HookAction(
                        "OnMinerPlace",
                        modLoader => {
#pragma warning disable CS0618 // 类型或成员已过时
                            modLoader.OnMinerPlace(
                                miner,
                                raycastResult,
                                x,
                                y,
                                z,
                                value,
                                out bool Placed
                            );
#pragma warning restore CS0618 // 类型或成员已过时
                            placed |= Placed;
                            return false;
                        }
                    );
                    ModsManager.HookAction(
                        "OnMinerPlace",
                        modLoader => {
                            modLoader.OnMinerPlace(
                                miner,
                                raycastResult,
                                x,
                                y,
                                z,
                                value,
                                placementData,
                                out bool Placed
                            );
                            placed |= Placed;
                            return false;
                        }
                    );
                    if (placed) {
                        return true;
                    }
                    if (!miner.m_canSqueezeBlock) {
                        if (miner.m_subsystemTerrain.Terrain.GetCellContents(x, y, z) != BuiltInBlocks.Air) {
                            return false;
                        }
                    }
                    if (y > 0
                        && y < TerrainColumn.HeightMinusOne
                        && (miner.m_canJumpToPlace
                            || ComponentMiner.IsBlockPlacingAllowed(miner.ComponentCreature.ComponentBody)
                            || miner.m_subsystemGameInfo.WorldSettings.GameMode <= GameMode.Survival)) {
                        bool flag = false;
                        if (block.GetIsCollidable(miner.ComponentCreature.ComponentBody, value)) {
                            BoundingBox boundingBox = miner.ComponentCreature.ComponentBody.BoundingBox;
                            boundingBox.Min += new Vector3(0.2f);
                            boundingBox.Max -= new Vector3(0.2f);
                            BoundingBox[] customCollisionBoxes = block.GetCustomCollisionBoxes(miner.m_subsystemTerrain, placementData.Value);
                            for (int i = 0; i < customCollisionBoxes.Length; i++) {
                                BoundingBox box = customCollisionBoxes[i];
                                box.Min += new Vector3(x, y, z);
                                box.Max += new Vector3(x, y, z);
                                if (boundingBox.Intersection(box)) {
                                    flag = true;
                                    break;
                                }
                            }
                        }
                        if (!flag) {
                            SubsystemBlockBehavior[] blockBehaviors =
                                miner.m_subsystemBlockBehaviors.GetBlockBehaviors(Terrain.ExtractContents(placementData.Value));
                            for (int i = 0; i < blockBehaviors.Length; i++) {
                                blockBehaviors[i].OnItemPlaced(x, y, z, ref placementData, value);
                            }
                            long oldValue = miner.m_subsystemTerrain.Terrain.GetCellValue(x, y, z);
                            bool isClientPredictedPlace = NetworkManager.IsClientRunning
                                && !NetworkManager.IsServerRunning
                                && miner.ComponentPlayer?.PlayerData?.IsMainPlayer == true;
                            Point3 target = new(x, y, z);
                            if (!miner.m_subsystemTerrain.TryDestroyCell(0, target, placementData.Value, noDrop: isClientPredictedPlace,
                                noParticleSystem: false, expectedValue: oldValue)) {
                                return false;
                            }
                            miner.LastPlacementOperation = new ComponentMiner.PlacementOperation {
                                CellFace = new CellFace(x, y, z, placementData.CellFace.Face),
                                OldValue = oldValue,
                                Value = miner.m_subsystemTerrain.Terrain.GetCellValue(target)
                            };
                            miner.m_subsystemAudio.PlaySound(
                                "Audio/BlockPlaced",
                                1f,
                                0f,
                                new Vector3(placementData.CellFace.X, placementData.CellFace.Y, placementData.CellFace.Z),
                                5f,
                                false
                            );
                            miner.Poke(false);
                            if (miner.ComponentCreature.PlayerStats != null) {
                                miner.ComponentCreature.PlayerStats.BlocksPlaced++;
                            }
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        internal bool Use(Ray3 ray) {
            SubsystemBlockBehavior[] blockBehaviors = miner.m_subsystemBlockBehaviors.GetBlockBehaviors(Terrain.ExtractContents(miner.ActiveBlockValue));
            for (int i = 0; i < blockBehaviors.Length; i++) {
                if (blockBehaviors[i].CanUse(miner) && blockBehaviors[i].OnUse(ray, miner)) {
                    miner.Poke(false);
                    return true;
                }
            }
            return false;
        }

        internal bool Interact(TerrainRaycastResult raycastResult) {
            SubsystemBlockBehavior[] blockBehaviors = miner.m_subsystemBlockBehaviors.GetBlockBehaviors(Terrain.ExtractContents(raycastResult.Value));
            for (int i = 0; i < blockBehaviors.Length; i++) {
                if (blockBehaviors[i].OnInteract(raycastResult, miner)) {
                    if (miner.ComponentCreature.PlayerStats != null) {
                        miner.ComponentCreature.PlayerStats.BlocksInteracted++;
                    }
                    miner.Poke(false);
                    return true;
                }
            }
            return false;
        }

        internal bool Interact(MovingBlocksRaycastResult raycastResult) {
            if (raycastResult.MovingBlock == null) {
                return false;
            }
            SubsystemBlockBehavior[] blockBehaviors = miner.m_subsystemBlockBehaviors.GetBlockBehaviors(
                Terrain.ExtractContents(raycastResult.MovingBlock.Value)
            );
            for (int i = 0; i < blockBehaviors.Length; i++) {
                if (blockBehaviors[i].OnInteract(raycastResult, miner)) {
                    if (miner.ComponentCreature.PlayerStats != null) {
                        miner.ComponentCreature.PlayerStats.BlocksInteracted++;
                    }
                    miner.Poke(false);
                    return true;
                }
            }
            return false;
        }
    }
}
