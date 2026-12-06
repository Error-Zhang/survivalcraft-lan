using Engine;

namespace Game.Gameplay {
    internal sealed class InteractionRaycaster(GameRuntimeServices runtime, SubsystemTerrain terrain, SubsystemBodies bodies,
        SubsystemMovingBlocks movingBlocks) {
        RaycastFilter m_idleFilter;

        public object Cast(Ray3 ray, RaycastMode mode, ComponentBody actor, Vector3 eyePosition, float reach,
            bool raycastTerrain, bool raycastBodies, bool raycastMovingBlocks) {
            Vector3 start = ray.Position;
            Vector3 direction = Vector3.Normalize(ray.Direction);
            Vector3 end = start + direction * Math.Max(reach + 1f, 15f);

            // 借出筛选器后才执行检测，回调里嵌套查询时会拿到另一份状态。
            RaycastFilter filter = Interlocked.Exchange(ref m_idleFilter, null) ?? new RaycastFilter(runtime, terrain);
            filter.Prepare(start, direction, eyePosition, reach, actor, mode);
            try {
                BodyRaycastResult? bodyHit = raycastBodies ? bodies.Raycast(start, end, 0.35f, filter.BodyPredicate) : null;
                MovingBlocksRaycastResult? movingHit = raycastMovingBlocks ? movingBlocks.Raycast(start, end, true) : null;
                TerrainRaycastResult? terrainHit = raycastTerrain ? terrain.Raycast(start, end, true, true, filter.BlockPredicate) : null;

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
            }
            finally {
                filter.ClearActor();
                Interlocked.CompareExchange(ref m_idleFilter, filter, null);
            }
        }

        sealed class RaycastFilter {
            readonly GameRuntimeServices m_runtime;
            readonly SubsystemTerrain m_terrain;
            Vector3 m_start;
            Vector3 m_direction;
            Vector3 m_eyePosition;
            float m_reachSquared;
            ComponentBody m_actor;
            RaycastMode m_mode;

            internal readonly Func<ComponentBody, float, bool> BodyPredicate;
            internal readonly Func<long, float, bool> BlockPredicate;

            internal RaycastFilter(GameRuntimeServices runtime, SubsystemTerrain terrain) {
                m_runtime = runtime;
                m_terrain = terrain;
                BodyPredicate = CanHitBody;
                BlockPredicate = CanHitBlock;
            }

            internal void Prepare(Vector3 start, Vector3 direction, Vector3 eyePosition, float reach, ComponentBody actor, RaycastMode mode) {
                m_start = start;
                m_direction = direction;
                m_eyePosition = eyePosition;
                m_reachSquared = reach * reach;
                m_actor = actor;
                m_mode = mode;
            }

            internal void ClearActor() => m_actor = null;

            bool WithinReach(float distance) =>
                Vector3.DistanceSquared(m_start + distance * m_direction, m_eyePosition) <= m_reachSquared;

            bool CanHitBody(ComponentBody body, float distance) =>
                WithinReach(distance)
                && body.Entity != m_actor.Entity
                && !body.IsChildOfBody(m_actor)
                && !m_actor.IsChildOfBody(body)
                && Vector3.Dot(Vector3.Normalize(body.BoundingBox.Center() - m_start), m_direction) > 0.7f;

            bool CanHitBlock(long value, float distance) {
                if (!WithinReach(distance)) {
                    return false;
                }
                Block block = m_runtime.BlockRegistry.Blocks[Terrain.ExtractContents(value)];
                // 忽略射线起点背后的交叉面片方块。
                if (distance == 0f && block is CrossBlock
                    && Vector3.Dot(m_direction, new Vector3(Terrain.ToCell(m_start)) + new Vector3(0.5f) - m_start) < 0f) {
                    return false;
                }
                return m_mode switch {
                    RaycastMode.Digging => !block.GetIsDiggingTransparent(value),
                    RaycastMode.Interaction => !block.IsPlacementTransparent_(value) || block.IsInteractive(m_terrain, value),
                    RaycastMode.Gathering => block.IsGatherable_(value),
                    _ => false
                };
            }
        }
    }
}
