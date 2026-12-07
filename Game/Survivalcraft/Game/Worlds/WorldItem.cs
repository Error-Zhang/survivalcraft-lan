using Engine;
using Engine.Graphics;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    public class WorldItem {
        public long Value;

        public Vector3 Position;

        public Vector3 Velocity;

        public double CreationTime;

        public int Light;

        public bool ToRemove;

        public IInventory Creator; //指明该弹射物，掉落物是从哪一个IInventory生成的。目前这里没有完善。可以实现发射器攻击会让mod生物试图毁坏发射器等操作。

        public bool IsFireProof = false; //该弹射物和掉落物防火，不会被火焰或熔岩烧毁

        public float? MaxTimeExist;

        public float ExplosionMass = 20f;

        public bool LogDrawError = true;

        public Project Project;

        public Entity OwnerEntity;

        public Func<Terrain> CurrentTerrain;

        public Func<float> CalcVisibilityRange;

        public Func<DrawBlockEnvironmentData> DrawBlockEnvironmentData;

        public Func<SubsystemSky.CalculateFogDelegate> CalculateFog;

        public Func<PrimitivesRenderer3D> PrimitivesRenderer;

        protected SubsystemTerrain m_subsystemTerrain;

        public SubsystemTerrain SubsystemTerrain => m_subsystemTerrain ??= Project?.FindSubsystem<SubsystemTerrain>();

        protected BlockRegistrySnapshot Registry => (SubsystemTerrain?.RuntimeServices ?? GameRuntimeServices.Application).BlockRegistry;

        // 模组可通过这个字典交换世界物件上的数据。
        public ValuesDictionary DictionaryForOtherMods = new();

        public virtual void InitializeData(Func<Terrain> terrain,
            Func<DrawBlockEnvironmentData> drawBlockEnvironmentData,
            Func<float> calcVisibilityRange,
            Func<SubsystemSky.CalculateFogDelegate> calculateFog,
            Func<PrimitivesRenderer3D> primitivesRenderer) {
            CurrentTerrain = terrain;
            DrawBlockEnvironmentData = drawBlockEnvironmentData;
            CalculateFog = calculateFog;
            CalcVisibilityRange = calcVisibilityRange;
            PrimitivesRenderer = primitivesRenderer;
        }

        protected bool TryRaycastTerrain(Vector3 start, Vector3 end, out TerrainRaycastResult? hit) =>
            SubsystemTerrain is SubsystemTerrain terrain
                ? terrain.TryRaycastCollision(start, end, out hit)
                : SubsystemTerrain.TryRaycastCollision(CurrentTerrain(), start, end, out hit);

        protected int StableHash(int salt = 0) {
            unchecked {
                int hash = (int)2166136261;
                hash = (hash ^ salt) * 16777619;
                hash = (hash ^ Value.GetHashCode()) * 16777619;
                hash = (hash ^ (int)MathUtils.Remainder(CreationTime * 1000.0, int.MaxValue)) * 16777619;
                hash = (hash ^ Terrain.ToCell(Position.X)) * 16777619;
                hash = (hash ^ Terrain.ToCell(Position.Y)) * 16777619;
                hash = (hash ^ Terrain.ToCell(Position.Z)) * 16777619;
                return hash & int.MaxValue;
            }
        }

        public virtual void UnderExplosion(Vector3 impulse, float damage) { }
        public virtual void Load(ValuesDictionary valuesDictionary) { }
    }
}
