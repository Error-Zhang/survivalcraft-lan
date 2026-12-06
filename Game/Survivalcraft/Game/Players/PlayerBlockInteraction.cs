using Engine;
using InteractAction = Game.ComponentPlayer.InteractAction;

namespace Game.Gameplay {
    internal readonly record struct BlockInteractionTarget(Ray3? Ray, TerrainRaycastResult? TerrainHit, MovingBlocksRaycastResult? MovingHit) {
        internal bool Execute(ComponentMiner miner, InteractAction action) => action switch {
            InteractAction.Use => Ray is Ray3 useRay && miner.Use(useRay),
            InteractAction.Interact => MovingHit is MovingBlocksRaycastResult moving
                ? miner.Interact(moving)
                : TerrainHit is TerrainRaycastResult terrain && miner.Interact(terrain),
            InteractAction.Place => TerrainHit is TerrainRaycastResult placement && miner.Place(placement),
            _ => false
        };
    }

    internal static class PlayerBlockInteraction {
        internal static TerrainRaycastResult? RefreshTerrainHit(Terrain terrain, TerrainRaycastResult hit) {
            CellFace cell = hit.CellFace;
            long currentValue = terrain.GetCellValue(cell.X, cell.Y, cell.Z);
            // 等待动作期间光照可以重新计算，方块编号和状态必须一致。
            if (Terrain.ReplaceLight(currentValue, 0) != Terrain.ReplaceLight(hit.Value, 0)) {
                return null;
            }

            hit.Value = currentValue;
            return hit;
        }

        public static (int Use, int Place, int Interact, TerrainRaycastResult? Terrain, MovingBlocksRaycastResult? Moving) Detect(
            ComponentMiner miner, Block heldBlock, Ray3 ray) {
            object hit = miner.Raycast(ray, RaycastMode.Interaction);
            long heldValue = miner.ActiveBlockValue;
            int use = miner.m_subsystemBlockBehaviors.GetUsePriority(heldValue, miner);
            if (hit is MovingBlocksRaycastResult movingHit) {
                long value = movingHit.MovingBlock?.Value ?? BuiltInBlocks.Air;
                int interact = value == BuiltInBlocks.Air ? 0 : GetInteractionPriority(miner.RuntimeServices.BlockRegistry, miner.m_subsystemTerrain, value);
                return (use, 0, interact, null, movingHit);
            }
            if (hit is TerrainRaycastResult terrainHit) {
                int place = heldBlock.IsPlaceable_(heldValue) ? heldBlock.Properties.Interaction.PriorityPlace : 0;
                int interact = GetInteractionPriority(miner.RuntimeServices.BlockRegistry, miner.m_subsystemTerrain, terrainHit.Value);
                return (use, place, interact, terrainHit, null);
            }
            return (use, 0, 0, null, null);
        }

        public static InteractAction Execute(ComponentMiner miner, int usePriority, int placePriority, int interactPriority,
            Ray3? ray, TerrainRaycastResult? terrainHit, MovingBlocksRaycastResult? movingHit) {
            BlockInteractionTarget target = new(ray, terrainHit, movingHit);
            // 同优先级时，依次尝试使用手持物品、交互、放置方块。
            while (usePriority > 0 || interactPriority > 0 || placePriority > 0) {
                if (usePriority >= interactPriority && usePriority >= placePriority) {
                    usePriority = 0;
                    if (target.Execute(miner, InteractAction.Use)) {
                        return InteractAction.Use;
                    }
                }
                else if (interactPriority >= placePriority) {
                    interactPriority = 0;
                    if (target.Execute(miner, InteractAction.Interact)) {
                        return InteractAction.Interact;
                    }
                }
                else {
                    placePriority = 0;
                    if (target.Execute(miner, InteractAction.Place)) {
                        return InteractAction.Place;
                    }
                }
            }
            return InteractAction.None;
        }

        static int GetInteractionPriority(BlockRegistrySnapshot blockRegistry, SubsystemTerrain terrain, long value) {
            Block block = blockRegistry.Blocks[Terrain.ExtractContents(value)];
            return terrain != null && block.IsInteractive(terrain, value) ? block.Properties.Interaction.PriorityInteract : 0;
        }
    }
}
