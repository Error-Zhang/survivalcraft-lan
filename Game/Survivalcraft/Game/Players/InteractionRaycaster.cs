using Engine;

namespace Game.Gameplay {
    internal sealed class InteractionRaycaster(GameRuntimeServices runtime, SubsystemTerrain terrain, SubsystemBodies bodies,
        SubsystemMovingBlocks movingBlocks) {
        public object Cast(Ray3 ray, RaycastMode mode, ComponentBody actor, Vector3 eyePosition, float reach,
            bool raycastTerrain, bool raycastBodies, bool raycastMovingBlocks) {
            Vector3 start = ray.Position;
            Vector3 direction = Vector3.Normalize(ray.Direction);
            Vector3 end = start + direction * Math.Max(reach + 1f, 15f);
            Point3 startCell = Terrain.ToCell(start);
            float reachSquared = reach * reach;

            BodyRaycastResult? bodyHit = raycastBodies ? bodies.Raycast(start, end, 0.35f, CanHitBody) : null;
            MovingBlocksRaycastResult? movingHit = raycastMovingBlocks ? movingBlocks.Raycast(start, end, true) : null;
            TerrainRaycastResult? terrainHit = raycastTerrain ? terrain.Raycast(start, end, true, true, CanHitBlock) : null;

            float bodyDistance = bodyHit?.Distance ?? float.PositiveInfinity;
            float movingDistance = movingHit?.Distance ?? float.PositiveInfinity;
            float terrainDistance = terrainHit?.Distance ?? float.PositiveInfinity;
            if (bodyDistance < movingDistance && bodyDistance < terrainDistance) {
                return bodyHit.Value;
            }
            if (movingDistance < bodyDistance && movingDistance < terrainDistance) {
                return movingHit.Value;
            }
            if (terrainDistance < bodyDistance && terrainDistance < movingDistance) {
                return terrainHit.Value;
            }
            return new Ray3(start, direction);

            bool WithinReach(float distance) =>
                Vector3.DistanceSquared(start + distance * direction, eyePosition) <= reachSquared;

            bool CanHitBody(ComponentBody body, float distance) =>
                WithinReach(distance)
                && body.Entity != actor.Entity
                && !body.IsChildOfBody(actor)
                && !actor.IsChildOfBody(body)
                && Vector3.Dot(Vector3.Normalize(body.BoundingBox.Center() - start), direction) > 0.7f;

            bool CanHitBlock(int value, float distance) {
                if (!WithinReach(distance)) {
                    return false;
                }
                Block block = runtime.BlockRegistry.Blocks[Terrain.ExtractContents(value)];
                // A cross-shaped block behind the ray origin should not capture the interaction.
                if (distance == 0f && block is CrossBlock
                    && Vector3.Dot(direction, new Vector3(startCell) + new Vector3(0.5f) - start) < 0f) {
                    return false;
                }
                return mode switch {
                    RaycastMode.Digging => !block.GetIsDiggingTransparent(value),
                    RaycastMode.Interaction => !block.IsPlacementTransparent_(value) || block.IsInteractive(terrain, value),
                    RaycastMode.Gathering => block.IsGatherable_(value),
                    _ => false
                };
            }
        }
    }
}
