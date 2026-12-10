using System.Globalization;
using Engine;
using GameEntitySystem;
using System;
using TemplatesDatabase;
using Survivalcraft.Simulation.Food;

namespace Game {
    [ComponentTemplate("Furnace")]
    public class ComponentFurnace : ComponentInventoryBase, IUpdateable {
        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemExplosions m_subsystemExplosions;

        public ComponentBlockEntity m_componentBlockEntity;

        #region 1.8.1.1变量

        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemTime m_subsystemTime;

        public FireParticleSystem m_fireParticleSystem;

        public SubsystemParticles m_subsystemParticles;

        public SubsystemFoodInstances m_subsystemFoodInstances;

        public bool StopFuelWhenNoRecipeIsActive = true;

        public float SmeltSpeed = 0.15f;

        /// <summary>
        ///     没有燃料时，冶炼进度倒退速率
        /// </summary>
        public float SmeltProgressReductionSpeed = float.PositiveInfinity;

        /// <summary>
        ///     使用燃料时，燃料实际补充的时间倍数
        /// </summary>
        public float FuelTimeEfficiency = 1f;

        /// <summary>
        ///     燃料耗尽时间
        ///     开发时，注意这个不能改成{get;set;}形式，否则会出现mod兼容问题
        /// </summary>
        public float m_fuelEndTime;

        public virtual float FireTimeRemaining => m_fireTimeRemaining;

        #endregion

        public int m_furnaceSize;

        public string[] m_matchedIngredients = new string[9];

        public virtual float m_fireTimeRemaining { get; set; }

        public float m_heatLevel;

        public bool m_updateSmeltingRecipe;

        public CraftingRecipe m_smeltingRecipe;

        public CookingSession m_cookingSession;

        public float m_smeltingProgress;

        public virtual int RemainsSlotIndex => SlotsCount - 1;

        public virtual int ResultSlotIndex => SlotsCount - 2;

        public virtual int FuelSlotIndex => SlotsCount - 3;

        public virtual float HeatLevel => m_heatLevel;

        public virtual float SmeltingProgress => m_smeltingProgress;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public override int GetSlotCapacity(int slotIndex, long value) {
            if (slotIndex == FuelSlotIndex) {
                if (RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(value)].GetFuelHeatLevel(value) > 0f) {
                    return base.GetSlotCapacity(slotIndex, value);
                }
                return 0;
            }
            return base.GetSlotCapacity(slotIndex, value);
        }

        public override void AddSlotItems(int slotIndex, long value, int count) {
            m_updateSmeltingRecipe = true;
            base.AddSlotItems(slotIndex, value, count);
        }

        public override int RemoveSlotItems(int slotIndex, int count) {
            m_updateSmeltingRecipe = true;
            return base.RemoveSlotItems(slotIndex, count);
        }

        public override void OnEntityRemoved() {
            m_subsystemParticles.RemoveParticleSystem(m_fireParticleSystem);
        }

        public virtual void Update(float dt) {
            m_fuelEndTime = (float)(m_subsystemGameInfo.TotalElapsedGameTime + m_fireTimeRemaining);
            if (m_heatLevel > 0f) {
                m_fireTimeRemaining = MathUtils.Max(0f, m_fireTimeRemaining - dt);
                if (m_fireTimeRemaining == 0f) {
                    m_heatLevel = 0f;
                }
            }
            ModsManager.HookAction("OnNetworkFurnaceUpdate", loader => loader.OnNetworkFurnaceUpdate(this));
            if (!NetworkManager.IsClientRunning) {
                if (m_updateSmeltingRecipe) {
                    UpdateSmeltingRecipe();
                }
                if (m_smeltingRecipe == null) //没有配方，处理空烧
                {
                    if (m_cookingSession == null && StopFuelWhenNoRecipeIsActive) {
                        StopSmelting(true);
                    }
                }
                if ((m_smeltingRecipe != null || m_cookingSession != null)
                    && m_fireTimeRemaining <= 0f) {
                    UseFuel();
                }
                if (m_cookingSession != null && m_fireTimeRemaining <= 0f) {
                    m_cookingSession.Cancel();
                    m_cookingSession = null;
                    m_smeltingProgress = 0f;
                    m_updateSmeltingRecipe = true;
                }

                if (m_fireTimeRemaining <= 0f) {
                    m_smeltingRecipe = null;
                    m_smeltingProgress = MathUtils.Max(0, m_smeltingProgress - dt * SmeltProgressReductionSpeed);
                }

                if (m_smeltingRecipe != null) {
                    m_smeltingProgress = MathUtils.Min(m_smeltingProgress + SmeltSpeed * dt, 1f);
                    if (m_smeltingProgress >= 1f) {
                        for (int i = 0; i < m_furnaceSize; i++) {
                            if (m_slots[i].Count > 0) {
                                RemoveSlotItems(i, 1);
                            }
                        }
                        AddSlotItems(ResultSlotIndex, m_smeltingRecipe.ResultValue, m_smeltingRecipe.ResultCount);
                        if (m_smeltingRecipe.RemainsValue != 0
                            && m_smeltingRecipe.RemainsCount > 0) {
                            AddSlotItems(RemainsSlotIndex, m_smeltingRecipe.RemainsValue, m_smeltingRecipe.RemainsCount);
                        }
                        m_smeltingRecipe = null;
                        m_smeltingProgress = 0f;
                        m_updateSmeltingRecipe = true;
                    }
                }
                else if (m_cookingSession != null) {
                    m_cookingSession.Advance(dt);
                    m_smeltingProgress = 1f - m_cookingSession.RemainingTime / m_cookingSession.ProcessTime;
                    if (m_cookingSession.State == CookingSessionState.Completed) {
                        for (int i = 0; i < m_furnaceSize; i++) {
                            if (m_slots[i].Count > 0) {
                                RemoveSlotItems(i, 1);
                            }
                        }
                        AddSlotItems(ResultSlotIndex, m_subsystemFoodInstances.Add(m_cookingSession), 1);
                        m_cookingSession = null;
                        m_smeltingProgress = 0f;
                        m_updateSmeltingRecipe = true;
                    }
                }
            }
            //根据熔炉燃烧状态调整方块值
            long cellValue = m_componentBlockEntity.BlockValue;
            if (m_heatLevel > 0f) {
                m_fireParticleSystem.m_position = m_componentBlockEntity.Position + new Vector3(0.5f, 0.2f, 0.5f);
                if (Terrain.ExtractContents(cellValue) == RuntimeServices.BlockRegistry.BuiltIn.Furnace) {
                    m_subsystemParticles.AddParticleSystem(m_fireParticleSystem);
                    m_componentBlockEntity.BlockValue = Terrain.ReplaceContents(cellValue, RuntimeServices.BlockRegistry.BuiltIn.LitFurnace);
                }
            }
            else {
                if (Terrain.ExtractContents(cellValue) == RuntimeServices.BlockRegistry.BuiltIn.LitFurnace) {
                    m_subsystemParticles.RemoveParticleSystem(m_fireParticleSystem);
                    m_componentBlockEntity.BlockValue = Terrain.ReplaceContents(cellValue, RuntimeServices.BlockRegistry.BuiltIn.Furnace);
                }
            }
        }

        /// <summary>
        ///     更新配方逻辑
        /// </summary>
        public virtual void UpdateSmeltingRecipe() {
            m_updateSmeltingRecipe = false;
            m_cookingSession?.Cancel();
            m_cookingSession = null;
            float heatLevel = 0f;
            if (m_heatLevel > 0f) {
                heatLevel = m_heatLevel;
            }
            else {
                Slot slot = m_slots[FuelSlotIndex];
                if (slot.Count > 0) {
                    int num = Terrain.ExtractContents(slot.Value);
                    heatLevel = RuntimeServices.BlockRegistry.Blocks[num].GetFuelHeatLevel(slot.Value);
                }
            }
            CraftingRecipe recipe = FindSmeltingRecipe(heatLevel);
            if (!HasSameSmeltingRecipe(m_smeltingRecipe, recipe)) {
                m_smeltingProgress = 0f;
            }
            m_smeltingRecipe = recipe is { ResultValue: not 0 } ? recipe : null;
            if (m_smeltingRecipe == null) {
                TryStartCookingSession(heatLevel);
            }
        }

        static bool HasSameSmeltingRecipe(CraftingRecipe current, CraftingRecipe next) {
            // 配方目录返回独立副本，给相同配方补料时按配方内容保留进度。
            return ReferenceEquals(current, next)
                || (current != null && next != null
                    && current.ResultValue == next.ResultValue
                    && current.ResultCount == next.ResultCount
                    && current.RemainsValue == next.RemainsValue
                    && current.RemainsCount == next.RemainsCount
                    && current.RequiredHeatLevel == next.RequiredHeatLevel
                    && current.RequiredPlayerLevel == next.RequiredPlayerLevel
                    && current.Ingredients.AsSpan().SequenceEqual(next.Ingredients));
        }

        /// <summary>
        ///     使用燃料逻辑，目前返回值在API熔炉中无作用
        /// </summary>
        /// <returns>是否成功消耗燃料</returns>
        public virtual bool UseFuel() {
            Point3 coordinates = m_componentBlockEntity.Coordinates;
            Slot slot2 = m_slots[FuelSlotIndex];
            if (slot2.Count > 0) {
                long fuelValue = slot2.Value;
                int num2 = Terrain.ExtractContents(fuelValue);
                Block block = RuntimeServices.BlockRegistry.Blocks[num2];
                if (block.GetExplosionPressure(fuelValue) > 0f) {
                    RemoveSlotItems(FuelSlotIndex, slot2.Count);
                    m_subsystemExplosions.TryExplodeBlock(coordinates.X, coordinates.Y, coordinates.Z, fuelValue);
                }
                else if (block.GetFuelHeatLevel(fuelValue) > 0f
                    && RemoveSlotItems(FuelSlotIndex, 1) == 1) {
                    m_fireTimeRemaining = block.GetFuelFireDuration(fuelValue) * FuelTimeEfficiency;
                    m_heatLevel = block.GetFuelHeatLevel(fuelValue);
                    return true;
                }
            }
            return false;
        }

        public virtual void StopSmelting(bool resetProgress) {
            m_heatLevel = 0f;
            m_fireTimeRemaining = 0f;
            m_cookingSession?.Cancel();
            m_cookingSession = null;
            if (resetProgress) {
                m_smeltingProgress = 0f;
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemExplosions = Project.FindSubsystem<SubsystemExplosions>(true);
            m_componentBlockEntity = Entity.FindComponent<ComponentBlockEntity>(true);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemParticles = Project.FindSubsystem<SubsystemParticles>(true);
            m_subsystemFoodInstances = Project.FindSubsystem<SubsystemFoodInstances>(true);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_furnaceSize = SlotsCount - 3;
            m_fireTimeRemaining = valuesDictionary.GetValue<float>("FireTimeRemaining");
            m_heatLevel = valuesDictionary.GetValue<float>("HeatLevel");
            m_updateSmeltingRecipe = true;
            m_fireParticleSystem = new FireParticleSystem(m_componentBlockEntity.Position + new Vector3(0.5f, 0.2f, 0.5f), 0.15f, 16f);
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            base.Save(valuesDictionary);
            valuesDictionary.SetValue("FireTimeRemaining", m_fireTimeRemaining);
            valuesDictionary.SetValue("HeatLevel", m_heatLevel);
        }

        public virtual CraftingRecipe FindSmeltingRecipe(float heatLevel) {
            if (heatLevel > 0f) {
                for (int i = 0; i < m_furnaceSize; i++) {
                    long slotValue = GetSlotValue(i);
                    int num = Terrain.ExtractContents(slotValue);
                    int num2 = Terrain.ExtractData(slotValue);
                    if (GetSlotCount(i) > 0) {
                        Block block = RuntimeServices.BlockRegistry.Blocks[num];
                        m_matchedIngredients[i] = $"{block.GetCraftingId(slotValue)}:{num2.ToString(CultureInfo.InvariantCulture)}";
                    }
                    else {
                        m_matchedIngredients[i] = null;
                    }
                }
                ComponentPlayer componentPlayer = FindInteractingPlayer();
                float playerLevel = componentPlayer?.PlayerData.Level ?? 1f;
                CraftingRecipe craftingRecipe;
                craftingRecipe = CraftingRecipesManager.FindMatchingRecipe(m_subsystemTerrain, m_matchedIngredients, heatLevel, playerLevel);
                if (craftingRecipe != null
                    && craftingRecipe.ResultValue != 0) {
                    if (craftingRecipe.RequiredHeatLevel <= 0f) {
                        craftingRecipe = null;
                    }
                    if (craftingRecipe != null) {
                        Slot slot = m_slots[ResultSlotIndex];
                        int resultBlock = Terrain.ExtractContents(craftingRecipe.ResultValue);
                        int resultCapacity = RuntimeServices.BlockRegistry.Blocks[resultBlock].GetMaxStacking(craftingRecipe.ResultValue);
                        if ((slot.Count != 0 && craftingRecipe.ResultValue != slot.Value)
                            || craftingRecipe.ResultCount > resultCapacity - slot.Count) {
                            craftingRecipe = null;
                        }
                    }
                    if (craftingRecipe != null
                        && craftingRecipe.RemainsValue != 0
                        && craftingRecipe.RemainsCount > 0) {
                        if (m_slots[RemainsSlotIndex].Count == 0
                            || m_slots[RemainsSlotIndex].Value == craftingRecipe.RemainsValue) {
                            if (RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(craftingRecipe.RemainsValue)].GetMaxStacking(craftingRecipe.RemainsValue)
                                - m_slots[RemainsSlotIndex].Count
                                < craftingRecipe.RemainsCount) {
                                craftingRecipe = null;
                            }
                        }
                        else {
                            craftingRecipe = null;
                        }
                    }
                }
                if (craftingRecipe != null
                    && !string.IsNullOrEmpty(craftingRecipe.Message)) {
                    if (componentPlayer != null) {
                        if (componentPlayer.PlayerData == null || componentPlayer.PlayerData.IsMainPlayer) {
                            componentPlayer.ComponentGui.DisplaySmallMessage(craftingRecipe.Message, Color.White, true, true);
                        }
                        else {
                            ModsManager.HookAction("OnNetworkFurnaceSmeltingMessage", loader => loader.OnNetworkFurnaceSmeltingMessage(this, componentPlayer, craftingRecipe.Message));
                        }
                    }
                }
                return craftingRecipe;
            }
            return null;
        }

        private void TryStartCookingSession(float heatLevel) {
            if (m_subsystemFoodInstances == null
                || heatLevel <= 0f
                || GetSlotCount(ResultSlotIndex) > 0) {
                return;
            }
            List<FoodPortion> portions = [];
            for (int i = 0; i < m_furnaceSize; i++) {
                if (GetSlotCount(i) <= 0) {
                    continue;
                }
                long value = GetSlotValue(i);
                if (m_subsystemFoodInstances.TryGet(value, out FoodInstance cookedFood)) {
                    portions.Add(cookedFood.ToPortion());
                    continue;
                }
                Block block = RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(value)];
                FoodDefinition definition = FoodDefinitionProvider.Get(block, value);
                if (definition.Values.Energy <= 0f
                    && definition.Values.Water == 0f
                    && definition.Values.Salt <= 0f
                    && definition.Values.Nutrition <= 0f
                    && definition.Tags.Count == 0) {
                    continue;
                }
                portions.Add(new FoodPortion(definition, 1f));
            }
            if (portions.Count == 0 || portions.Count > 4) {
                return;
            }
            CookingComponentDefinition oven = CookingComponentDefinitions.CreateDefaults()
                .Single(component => component.Id == "oven");
            ComponentPlayer player = FindInteractingPlayer();
            float skill = player == null ? 0f : MathUtils.Saturate((player.PlayerData.Level - 1f) / 20f);
            string instanceId = $"furnace:{m_componentBlockEntity.Coordinates}:{m_subsystemGameInfo.TotalElapsedGameTime:0.###}";
            m_cookingSession = new CookingSession(
                instanceId,
                new CookingAssembly(oven),
                "bake",
                portions,
                skill,
                unchecked(instanceId.GetHashCode())
            );
        }
    }
}
