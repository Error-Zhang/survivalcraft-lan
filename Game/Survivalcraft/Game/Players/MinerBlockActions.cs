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

        internal bool Place(TerrainRaycastResult hit, long heldValue) {
            Block block = miner.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(heldValue)];
            if (!block.IsPlaceable_(heldValue)) {
                return false;
            }

            SubsystemTerrain terrain = miner.m_subsystemTerrain;
            BlockPlacementData placement = block.GetPlacementValue(terrain, miner, heldValue, hit);
            if (placement.Value == 0 || !placement.CellFace.TryGetAdjacentPoint(out Point3 target)
                || IsPlacementVetoed(hit, target, placement)) {
                return false;
            }
            if (PlaceThroughMods(hit, target, heldValue, placement)) {
                return true;
            }

            if ((!miner.m_canSqueezeBlock && terrain.Terrain.GetCellContents(target) != BuiltInBlocks.Air)
                || target.Y <= 0 || target.Y >= TerrainColumn.HeightMinusOne) {
                return false;
            }
            ComponentBody body = miner.ComponentCreature.ComponentBody;
            if (!miner.m_canJumpToPlace && !ComponentMiner.IsBlockPlacingAllowed(body)
                && miner.m_subsystemGameInfo.WorldSettings.Rules.GameMode > GameMode.Survival) {
                return false;
            }
            if (block.GetIsCollidable(body, heldValue) && PlacementIntersectsMiner(terrain, block, placement.Value, target, body)) {
                return false;
            }

            foreach (SubsystemBlockBehavior behavior in miner.m_subsystemBlockBehaviors.GetBlockBehaviors(Terrain.ExtractContents(placement.Value))) {
                behavior.OnItemPlaced(target.X, target.Y, target.Z, ref placement, heldValue);
            }
            long oldValue = terrain.Terrain.GetCellValue(target);
            bool predicted = NetworkManager.IsClientRunning && !NetworkManager.IsServerRunning
                && miner.ComponentPlayer?.PlayerData?.IsMainPlayer == true;
            if (!terrain.TryDestroyCell(0, target, placement.Value, noDrop: predicted, noParticleSystem: false, expectedValue: oldValue)) {
                return false;
            }

            miner.LastPlacementOperation = new ComponentMiner.PlacementOperation {
                CellFace = new CellFace(target, placement.CellFace.Face),
                OldValue = oldValue,
                Value = terrain.Terrain.GetCellValue(target)
            };
            miner.m_subsystemAudio.PlaySound("Audio/BlockPlaced", 1f, 0f, (Vector3)placement.CellFace.Point, 5f, false);
            miner.Poke(false);
            if (miner.ComponentCreature.PlayerStats != null) {
                miner.ComponentCreature.PlayerStats.BlocksPlaced++;
            }
            return true;
        }

        bool IsPlacementVetoed(TerrainRaycastResult hit, Point3 target, BlockPlacementData placement) {
            bool vetoed = false;
            ModsManager.HookAction(nameof(ModLoader.BeforeMinerPlace), loader => {
                loader.BeforeMinerPlace(miner, hit, target.X, target.Y, target.Z, placement, out bool veto);
                vetoed |= veto;
                return false;
            });
            return vetoed;
        }

        bool PlaceThroughMods(TerrainRaycastResult hit, Point3 target, long heldValue, BlockPlacementData placement) {
            bool placed = false;
            ModsManager.HookAction(nameof(ModLoader.OnMinerPlace), loader => {
#pragma warning disable CS0618
                loader.OnMinerPlace(miner, hit, target.X, target.Y, target.Z, heldValue, out bool handled);
#pragma warning restore CS0618
                placed |= handled;
                return false;
            });
            ModsManager.HookAction(nameof(ModLoader.OnMinerPlace), loader => {
                loader.OnMinerPlace(miner, hit, target.X, target.Y, target.Z, heldValue, placement, out bool handled);
                placed |= handled;
                return false;
            });
            return placed;
        }

        static bool PlacementIntersectsMiner(SubsystemTerrain terrain, Block block, long placedValue, Point3 target, ComponentBody body) {
            BoundingBox playerBounds = body.BoundingBox;
            playerBounds.Min += new Vector3(0.2f);
            playerBounds.Max -= new Vector3(0.2f);
            Vector3 translation = (Vector3)target;
            foreach (BoundingBox bounds in block.GetCustomCollisionBoxes(terrain, placedValue)) {
                BoundingBox worldBounds = new(bounds.Min + translation, bounds.Max + translation);
                if (playerBounds.Intersection(worldBounds)) {
                    return true;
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
