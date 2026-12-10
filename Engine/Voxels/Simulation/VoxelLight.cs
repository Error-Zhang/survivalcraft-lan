using System.Runtime.CompilerServices;

namespace Engine.Voxels.Simulation {
    public interface IVoxelLightNeighborhood {
        void SpreadInto(int x, int y, int z, int sourceLight);
    }

    public static class VoxelLight {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int AttenuateSkyLight(int light, bool transparent, int materialAttenuation) =>
            transparent ? Math.Max(light - materialAttenuation, 0) : 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryIncrease(int sourceLight, int currentLight, int materialAttenuation, int distanceAttenuation, out int light) {
            light = sourceLight - materialAttenuation - distanceAttenuation;
            return light > currentLight;
        }

        // 调用方提供目标方块的读写方式。结构体访问器避免创建委托或装箱。
        public static void SpreadToNeighbors<TNeighborhood>(
            ref TNeighborhood neighborhood,
            Point3 source,
            int sourceLight,
            VoxelWorldHeight height
        ) where TNeighborhood : struct, IVoxelLightNeighborhood {
            if (!height.ContainsCell(source.Y)) {
                return;
            }
            if (source.X > int.MinValue) {
                neighborhood.SpreadInto(source.X - 1, source.Y, source.Z, sourceLight);
            }
            if (source.X < int.MaxValue) {
                neighborhood.SpreadInto(source.X + 1, source.Y, source.Z, sourceLight);
            }
            if (source.Z > int.MinValue) {
                neighborhood.SpreadInto(source.X, source.Y, source.Z - 1, sourceLight);
            }
            if (source.Z < int.MaxValue) {
                neighborhood.SpreadInto(source.X, source.Y, source.Z + 1, sourceLight);
            }
            if (source.Y > height.MinY) {
                neighborhood.SpreadInto(source.X, source.Y - 1, source.Z, sourceLight);
            }
            if (source.Y < height.MaxY) {
                neighborhood.SpreadInto(source.X, source.Y + 1, source.Z, sourceLight);
            }
        }
    }
}
