using Engine;

namespace Game {
    public partial class ComponentMiner {
        long m_digTargetValue;

        public void BeginNetworkDigVisual(CellFace cellFace, long cellValue) {
            if (!NetworkDigVisualActive || !MatchesDigTarget(cellFace, cellValue)) {
                SetDigTarget(cellFace, cellValue);
                m_digProgress = 0f;
                Poke(true);
            }
            m_networkDigVisualValue = cellValue;
            NetworkDigVisualActive = true;
            m_lastDigFrameIndex = Time.FrameIndex;
        }

        public void EndNetworkDigVisual() {
            NetworkDigVisualActive = false;
            DigCellFace = null;
            m_digProgress = 0f;
            m_networkDigVisualValue = 0;
            m_digTargetValue = 0;
        }

        // 根据命中方块的规则解析联机挖掘命令实际要修改的格子。
        public virtual bool TryGetDigOperation(
            TerrainRaycastResult raycastResult,
            out BlockPlacementData digValue,
            out long oldValue
        ) {
            long hitValue = m_subsystemTerrain.Terrain.GetCellValue(
                raycastResult.CellFace.X,
                raycastResult.CellFace.Y,
                raycastResult.CellFace.Z
            );
            int contents = Terrain.ExtractContents(hitValue);
            if (contents == BuiltInBlocks.Air) {
                digValue = default;
                oldValue = 0;
                return false;
            }

            Block block = RuntimeServices.BlockRegistry.Blocks[contents];
            digValue = block.GetDigValue(
                m_subsystemTerrain,
                this,
                hitValue,
                ActiveBlockValue,
                raycastResult
            );
            oldValue = m_subsystemTerrain.Terrain.GetCellValue(
                digValue.CellFace.X,
                digValue.CellFace.Y,
                digValue.CellFace.Z
            );
            return Terrain.ExtractContents(oldValue) != BuiltInBlocks.Air;
        }

        public bool Dig(TerrainRaycastResult raycastResult, bool forceComplete = false) {
            if (AnyIsPending) {
                return false;
            }
            bool result = false;
            m_lastDigFrameIndex = Time.FrameIndex;
            CellFace cellFace = raycastResult.CellFace;
            long cellValue = m_subsystemTerrain.Terrain.GetCellValue(cellFace.Point);
            int cellContents = Terrain.ExtractContents(cellValue);
            if (cellContents == BuiltInBlocks.Air) {
                DigCellFace = null;
                m_digProgress = 0f;
                return false;
            }

            Block cellBlock = RuntimeServices.BlockRegistry.Blocks[cellContents];
            long activeBlockValue = ActiveBlockValue;
            int activeBlockContents = Terrain.ExtractContents(activeBlockValue);
            Block activeBlock = RuntimeServices.BlockRegistry.Blocks[activeBlockContents];
            if (!MatchesDigTarget(cellFace, cellValue)) {
                SetDigTarget(cellFace, cellValue);
                DigCellFaceChanged = true;
            }
            float digTimeWithActiveTool = CalculateDigTime(cellValue, activeBlockValue);
            m_digProgress = forceComplete
                ? 1f
                : digTimeWithActiveTool > 0f
                    ? MathUtils.Saturate((float)(m_subsystemTime.GameTime - m_digStartTime) / digTimeWithActiveTool)
                    : 1f;
            if (!IsLevelSufficientForTool(activeBlockValue)) {
                m_digProgress = 0f;
                if (m_subsystemTime.PeriodicGameTimeEvent(5.0, m_digStartTime + 1.0)) {
                    ComponentPlayer?.ComponentGui.DisplaySmallMessage(
                        string.Format(
                            LanguageControl.Get(fName, 1),
                            activeBlock.GetPlayerLevelRequired(activeBlockValue),
                            activeBlock.GetDisplayName(m_subsystemTerrain, activeBlockValue)
                        ),
                        Color.White,
                        true,
                        true
                    );
                }
            }
            bool flag2 = ComponentPlayer != null
                && !ComponentPlayer.ComponentInput.IsControlledByTouch
                && m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Creative;
            ModsManager.HookAction(
                "OnMinerDig",
                modLoader => {
                    modLoader.OnMinerDig(this, raycastResult, ref m_digProgress, out bool flag3);
                    flag2 |= flag3;
                    return false;
                }
            );
            if ((m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Survival || m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Harmless)
                && ComponentPlayer != null
                && digTimeWithActiveTool >= 3f
                && m_digProgress > 0.5f
                && (m_lastToolHintTime == 0.0 || Time.FrameStartTime - m_lastToolHintTime > 300.0)) {
                bool flag = digTimeWithActiveTool == CalculateDigTime(cellValue, 0); //flag:该物品挖掘时间和空手相同
                long bestInventoryToolValue = FindBestInventoryToolForDigging(cellValue);
                if (bestInventoryToolValue == 0) {
                    if (activeBlockContents != RuntimeServices.BlockRegistry.BuiltIn.Stick && flag) {
                        ComponentPlayer.ComponentGui.DisplaySmallMessage(LanguageControl.Get(fName, "11"), Color.White, true, true);
                        m_lastToolHintTime = Time.FrameStartTime;
                    }
                }
                else if (CalculateDigTime(cellValue, bestInventoryToolValue) < 0.5f * digTimeWithActiveTool || flag) {
                    string displayName = RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(bestInventoryToolValue)]
                        .GetDisplayName(m_subsystemTerrain, bestInventoryToolValue);
                    ComponentPlayer.ComponentGui.DisplaySmallMessage(
                        string.Format(LanguageControl.Get(fName, "12"), displayName),
                        Color.White,
                        true,
                        true
                    );
                    m_lastToolHintTime = Time.FrameStartTime;
                }
            }
            if (forceComplete || flag2 || (m_lastPokingPhase <= 0.5f && PokingPhase > 0.5f)) {
                if (m_digProgress >= 1f) {
                    DigCellFace = null;
                    if (flag2) {
                        Poke(true);
                    }
                    BlockPlacementData digValue = cellBlock.GetDigValue(m_subsystemTerrain, this, cellValue, activeBlockValue, raycastResult);
                    result = m_blockActions.CompleteDig(cellFace, cellValue, digValue, activeBlock.GetToolLevel(activeBlockValue));
                }
                else {
                    m_subsystemSoundMaterials.PlayImpactSound(cellValue, new Vector3(cellFace.X, cellFace.Y, cellFace.Z), 1f);
                    BlockDebrisParticleSystem particleSystem = cellBlock.CreateDebrisParticleSystem(
                        m_subsystemTerrain,
                        raycastResult.HitPoint(0.1f),
                        cellValue,
                        0.35f
                    );
                    Project.FindSubsystem<SubsystemParticles>(true).AddParticleSystem(particleSystem);
                }
            }
            return result;
        }

        bool MatchesDigTarget(CellFace target, long value) => DigCellFace is CellFace current && current.Point == target.Point
            && m_digTargetValue == Terrain.ReplaceLight(value, 0);

        internal bool TryReadCurrentDigTarget(CellFace target, out long value) {
            value = 0;
            return m_subsystemTerrain.TerrainUpdater.TryGetResidentCell(target.Point, out value)
                && Terrain.ExtractContents(value) != BuiltInBlocks.Air
                && MatchesDigTarget(target, value);
        }

        // 光照变化保留进度。同一格换成其它方块或状态后重新计时。
        void SetDigTarget(CellFace target, long value) {
            m_digStartTime = m_subsystemTime.GameTime;
            m_digTargetValue = Terrain.ReplaceLight(value, 0);
            DigCellFace = target;
        }

        // 联机服务端按已经验证的绝对坐标完成挖掘。
        public bool DigAtCell(CellFace cellFace, long newValue) => m_blockActions.DigAtCell(cellFace, newValue);

        public virtual float CalculateDigTime(long digValue, long toolValue) {
            Block target = RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(digValue)];
            float resilience = target.GetDigResilience(digValue);
            GameMode? playerMode = ComponentPlayer == null ? null : m_subsystemGameInfo.WorldSettings.Rules.GameMode;
            if (playerMode == GameMode.Creative) {
                return resilience < float.PositiveInfinity ? 0f : float.PositiveInfinity;
            }

            Block tool = RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(toolValue)];
            bool adventure = playerMode == GameMode.Adventure;
            float toolPower = target.GetBlockDigMethod(digValue) switch {
                BlockDigMethod.Shovel => tool.GetShovelPower(toolValue),
                BlockDigMethod.Quarry => tool.GetQuarryPower(toolValue),
                BlockDigMethod.Hack => tool.GetHackPower(toolValue),
                _ => adventure ? 0f : 1f
            };
            if (adventure && !(toolPower >= 2f)) {
                return float.PositiveInfinity;
            }

            float speed = toolPower * (adventure ? StrengthFactor : DigSpeedFactor);
            return speed > 0f ? MathUtils.Max(resilience / speed, 0f) : float.PositiveInfinity;
        }

        public virtual long FindBestInventoryToolForDigging(long digValue) {
            long result = 0;
            float num = CalculateDigTime(digValue, 0);
            foreach (IInventory item in Entity.FindComponents<IInventory>()) {
                if (item is ComponentCreativeInventory) {
                    continue;
                }
                for (int i = 0; i < item.SlotsCount; i++) {
                    long slotValue = item.GetSlotValue(i);
                    if (IsLevelSufficientForTool(slotValue)) {
                        float num2 = CalculateDigTime(digValue, slotValue);
                        if (num2 < num) {
                            num = num2;
                            result = slotValue;
                        }
                    }
                }
            }
            return result;
        }
    }
}
