using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    public abstract class SubsystemBlockBehavior : Subsystem {
        public virtual int[] HandledBlocks => [];

        public SubsystemTerrain SubsystemTerrain { get; set; }

        protected BlockRegistrySnapshot Registry => GameRuntimeServices.ForProject(Project).BlockRegistry;


        public Func<ComponentPlayer, bool> IsMainPlayer;

        public virtual void OnChunkInitialized(TerrainColumn chunk) { }

        public virtual void OnChunkDiscarding(TerrainColumn chunk) { }

        public virtual void OnBlockGenerated(long value, int x, int y, int z, bool isLoaded) { }

        public virtual void OnBlockAdded(long value, long oldValue, int x, int y, int z) { }

        public virtual void OnBlockRemoved(long value, long newValue, int x, int y, int z) { }

        public virtual void OnBlockModified(long value, long oldValue, int x, int y, int z) { }

        public virtual void OnBlockStartMoving(long value, long newValue, int x, int y, int z, MovingBlock movingBlock) {
            OnBlockRemoved(value, newValue, x, y, z);
        }

        public virtual void OnBlockStopMoving(long value, long oldValue, int x, int y, int z, MovingBlock movingBlock) {
            OnBlockAdded(value, oldValue, x, y, z);
        }

        public virtual void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) { }

        public virtual bool CanUse(ComponentMiner componentMiner) => true;

        public virtual bool OnUse(Ray3 ray, ComponentMiner componentMiner) => false;

        public virtual bool OnInteract(TerrainRaycastResult raycastResult, ComponentMiner componentMiner) => false;

        public virtual bool OnInteract(MovingBlocksRaycastResult movingBlocksRaycastResult, ComponentMiner componentMiner) => false;

        public virtual bool OnAim(Ray3 aim, ComponentMiner componentMiner, AimState state) => false;

        public virtual bool OnEditBlock(int x, int y, int z, long value, ComponentPlayer componentPlayer) => false;

        public virtual bool OnEditInventoryItem(IInventory inventory, int slotIndex, ComponentPlayer componentPlayer) => false;

        public virtual void OnItemPlaced(int x, int y, int z, ref BlockPlacementData placementData, long itemValue) { }

        public virtual void OnItemHarvested(int x, int y, int z, long blockValue, ref BlockDropValue dropValue, ref long newBlockValue) { }

        public virtual void OnCollide(CellFace cellFace, float velocity, ComponentBody componentBody) { }

        public virtual void OnExplosion(long value, int x, int y, int z, float damage) { }

        public virtual void OnFiredAsProjectile(Projectile projectile) { }

        public virtual bool OnHitAsProjectile(CellFace? cellFace, ComponentBody componentBody, WorldItem worldItem) => false;

        public virtual void OnHitByProjectile(CellFace cellFace, WorldItem worldItem) { }
        public virtual void OnHitByProjectile(MovingBlock movingBlock, WorldItem worldItem) { }

        public virtual int GetProcessInventoryItemCapacity(IInventory inventory, int slotIndex, long value) => 0;

        public virtual void ProcessInventoryItem(IInventory inventory,
            int slotIndex,
            long value,
            int count,
            int processCount,
            out long processedValue,
            out int processedCount) {
            throw new InvalidOperationException("Cannot process items.");
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            SubsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
        }

        public virtual void OnPickableGathered(Pickable pickable, ComponentPickableGatherer target, Vector3 distanceToTarget) { }
    }
}
