using System.Collections.ObjectModel;
using Engine;
using GameEntitySystem;

namespace Game {
    [SubsystemTemplate("BlockEntities")]
    public class SubsystemBlockEntities : Subsystem {
        readonly Dictionary<Point3, ComponentBlockEntity> m_blockEntities = [];

        readonly Dictionary<MovingBlock, ComponentBlockEntity> m_movingBlockEntities = new(ReferenceEqualityComparer.Instance);

        public IReadOnlyDictionary<Point3, ComponentBlockEntity> TerrainBlockEntities { get; }

        public SubsystemBlockEntities() =>
            TerrainBlockEntities = new ReadOnlyDictionary<Point3, ComponentBlockEntity>(m_blockEntities);

        public ComponentBlockEntity GetBlockEntity(int x, int y, int z) => GetBlockEntity(new Point3(x, y, z));

        public ComponentBlockEntity GetBlockEntity(Point3 coordinates) {
            m_blockEntities.TryGetValue(coordinates, out ComponentBlockEntity value);
            return value;
        }

        public ComponentBlockEntity GetBlockEntity(MovingBlock movingBlock) {
            m_movingBlockEntities.TryGetValue(movingBlock, out ComponentBlockEntity value);
            return value;
        }

        internal bool TryStartMoving(Point3 source, MovingBlock movingBlock) {
            if (MovingBlock.IsNullOrStopped(movingBlock)
                || !m_blockEntities.TryGetValue(source, out ComponentBlockEntity component)
                || component.Coordinates != source
                || component.MovingBlock != null
                || !m_movingBlockEntities.TryAdd(movingBlock, component)) {
                return false;
            }

            // 目的索引成功登记后才移除来源，冲突时保留原条目。
            m_blockEntities.Remove(source);
            component.MovingBlock = movingBlock;
            return true;
        }

        internal bool TryStopMoving(Point3 destination, MovingBlock movingBlock) {
            if (movingBlock?.MovingBlockSet?.Stopped != true
                || !m_movingBlockEntities.TryGetValue(movingBlock, out ComponentBlockEntity component)
                || !ReferenceEquals(component.MovingBlock, movingBlock)
                || !m_blockEntities.TryAdd(destination, component)) {
                return false;
            }

            m_movingBlockEntities.Remove(movingBlock);
            component.Coordinates = destination;
            component.MovingBlock = null;
            return true;
        }

        public override void OnEntityAdded(Entity entity) {
            ComponentBlockEntity componentBlockEntity = entity.FindComponent<ComponentBlockEntity>();
            if (componentBlockEntity != null) {
                if (!MovingBlock.IsNullOrStopped(componentBlockEntity.MovingBlock)) {
                    m_movingBlockEntities[componentBlockEntity.MovingBlock] = componentBlockEntity;
                }
                else if (componentBlockEntity.Coordinates.Y >= 0) {
                    if (m_blockEntities.TryGetValue(componentBlockEntity.Coordinates, out ComponentBlockEntity existing) && existing != componentBlockEntity && existing.Entity != null) {
                        existing.Entity.Project.RemoveEntity(existing.Entity, true);
                    }
                    m_blockEntities[componentBlockEntity.Coordinates] = componentBlockEntity;
                }
            }
        }

        public override void OnEntityRemoved(Entity entity) {
            ComponentBlockEntity componentBlockEntity = entity.FindComponent<ComponentBlockEntity>();
            if (componentBlockEntity == null) {
                return;
            }
            if (m_blockEntities.TryGetValue(componentBlockEntity.Coordinates, out ComponentBlockEntity current)
                && ReferenceEquals(current, componentBlockEntity)) {
                m_blockEntities.Remove(componentBlockEntity.Coordinates);
            }
            if (componentBlockEntity.MovingBlock is { } movingBlock
                && m_movingBlockEntities.TryGetValue(movingBlock, out ComponentBlockEntity currentMoving)
                && ReferenceEquals(currentMoving, componentBlockEntity)) {
                m_movingBlockEntities.Remove(movingBlock);
            }
        }
    }
}
