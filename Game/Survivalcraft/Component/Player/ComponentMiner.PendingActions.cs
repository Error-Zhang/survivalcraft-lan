using Engine;
using Game.Gameplay;

namespace Game {
    public partial class ComponentMiner {
        public virtual void ExecuteHit(TargetMode mode) {
            MinerAttackTarget target = m_pendingActions.Attack;
            if (!m_pendingActions.TryConsume(PendingAction.Attack)) {
                return;
            }

            if (mode == TargetMode.Reraycast) {
                Ray3 ray = GetTargetingRay();
                float reach = m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Creative
                    ? RuntimeServices.InteractionSettings.CreativeReach
                    : 5f;
                reach = Math.Min(reach, RuntimeServices.InteractionSettings.VisibilityRange);
                BodyRaycastResult? hit = m_subsystemBodies.Raycast(
                    ray.Position,
                    ray.Position + ray.Direction * (reach + 1f),
                    0.35f,
                    (body, distance) => Vector3.DistanceSquared(ray.Position + distance * ray.Direction, ray.Position) <= reach * reach
                        && body.Entity != Entity
                        && !body.IsChildOfBody(ComponentCreature.ComponentBody)
                        && !ComponentCreature.ComponentBody.IsChildOfBody(body)
                        && Vector3.Dot(Vector3.Normalize(body.BoundingBox.Center() - ray.Position), ray.Direction) > 0.7f
                );
                if (hit is not BodyRaycastResult currentHit) {
                    return;
                }
                target = new MinerAttackTarget(currentHit.ComponentBody, currentHit.HitPoint(), ray.Direction);
            }

            if (target.Body == null || !target.Body.Entity.IsAddedToProject || IsHoldingIronHammer || !IsToolLevelSufficientOrFeedback()) {
                return;
            }
            DoMeleeHit(target.Body, target.Point, target.Direction, pokeAfter: false);
        }

        public virtual bool ExecutePlace(TargetMode mode) {
            TerrainRaycastResult original = m_pendingActions.Placement;
            if (!m_pendingActions.TryConsume(PendingAction.Place)) {
                return false;
            }

            LastPlacementOperation = null;
            TerrainRaycastResult? hit = mode == TargetMode.Reraycast
                ? Raycast<TerrainRaycastResult>(GetTargetingRay(), RaycastMode.Interaction, true, false, false)
                : PlayerBlockInteraction.RefreshTerrainHit(m_subsystemTerrain.Terrain, original);
            return hit is TerrainRaycastResult currentHit && PlaceActiveBlock(currentHit);
        }

        public virtual bool ExecuteAim(TargetMode mode) {
            Ray3? original = m_pendingActions.AimRay;
            if (!m_pendingActions.TryConsume(PendingAction.Aim)) {
                return false;
            }

            Ray3? aim = mode == TargetMode.Reraycast ? GetTargetingRay() : original;
            return aim is Ray3 ray && DoAim(ray, AimState.Completed);
        }

        public virtual bool ExecuteUse(TargetMode mode) {
            Ray3 original = m_pendingActions.UseRay;
            if (!m_pendingActions.TryConsume(PendingAction.Use) || !IsToolLevelSufficientOrFeedback()) {
                return false;
            }

            Ray3 ray = mode == TargetMode.Reraycast ? GetTargetingRay() : original;
            return DoUse(ray);
        }

        public virtual bool ExecuteInteract(TargetMode mode) {
            BlockInteractionTarget target = m_pendingActions.Interaction;
            if (!m_pendingActions.TryConsume(PendingAction.Interact)) {
                return false;
            }

            if (mode == TargetMode.Reraycast) {
                Ray3 eye = GetTargetingRay();
                if (target.MovingHit.HasValue) {
                    return Raycast<MovingBlocksRaycastResult>(eye, RaycastMode.Interaction, false, false, true) is MovingBlocksRaycastResult moving
                        && DoInteractMoving(moving);
                }
                return Raycast<TerrainRaycastResult>(eye, RaycastMode.Interaction, true, false, false) is TerrainRaycastResult terrain
                    && DoInteractTerrain(terrain);
            }

            if (target.MovingHit is MovingBlocksRaycastResult movingHit) {
                return !MovingBlock.IsNullOrStopped(movingHit.MovingBlock) && DoInteractMoving(movingHit);
            }
            return target.TerrainHit is TerrainRaycastResult original
                && PlayerBlockInteraction.RefreshTerrainHit(m_subsystemTerrain.Terrain, original) is TerrainRaycastResult refreshed
                && DoInteractTerrain(refreshed);
        }

        // 动画使用等待中的方块值区分箱子等交互对象。
        public long InteractPendingValue {
            get {
                BlockInteractionTarget target = m_pendingActions.Interaction;
                return target.MovingHit?.MovingBlock?.Value ?? target.TerrainHit?.Value ?? 0;
            }
        }
    }
}
