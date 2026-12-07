using Engine;
using Engine.Voxels;

namespace Game {
    public partial class SubsystemTerrain {
        public virtual TerrainRaycastResult? Raycast(Vector3 start,
            Vector3 end,
            bool useInteractionBoxes,
            bool skipAirBlocks,
            Func<long, float, bool> action) {
            TryRaycast(start, end, useInteractionBoxes, skipAirBlocks, action, out TerrainRaycastResult? hit);
            return hit;
        }

        internal bool TryRaycast(Vector3 start,
            Vector3 end,
            bool useInteractionBoxes,
            bool skipAirBlocks,
            Func<long, float, bool> action,
            out TerrainRaycastResult? hit) =>
            TryRaycastCore(Terrain, RuntimeServices.BlockRegistry, this, start, end, useInteractionBoxes, skipAirBlocks, action,
                forMotion: false, out hit);

        // 用于脱离项目的射线查询。依赖游戏子系统的方块需要实例入口。
        public static TerrainRaycastResult? Raycast(Terrain terrain,
            Vector3 start,
            Vector3 end,
            bool useInteractionBoxes,
            bool skipAirBlocks,
            Func<long, float, bool> action) {
            TryRaycastCore(terrain, GameRuntimeServices.Application.BlockRegistry, null, start, end, useInteractionBoxes, skipAirBlocks, action,
                forMotion: false, out TerrainRaycastResult? hit);
            return hit;
        }

        // 运动射线可使用已驻留的区块。遇到缺失区块时返回 false，让调用方等待加载。
        internal bool TryRaycastCollision(Vector3 start, Vector3 end, out TerrainRaycastResult? hit) =>
            TryRaycastCore(Terrain, RuntimeServices.BlockRegistry, this, start, end, useInteractionBoxes: false, skipAirBlocks: true, action: null,
                forMotion: true, out hit);

        internal static bool TryRaycastCollision(Terrain terrain, Vector3 start, Vector3 end, out TerrainRaycastResult? hit) =>
            TryRaycastCore(terrain, GameRuntimeServices.Application.BlockRegistry, null, start, end,
                useInteractionBoxes: false, skipAirBlocks: true, action: null, forMotion: true, out hit);

        static bool TryRaycastCore(Terrain terrain,
            BlockRegistrySnapshot registry,
            SubsystemTerrain subsystem,
            Vector3 start,
            Vector3 end,
            bool useInteractionBoxes,
            bool skipAirBlocks,
            Func<long, float, bool> action,
            bool forMotion,
            out TerrainRaycastResult? hit) {
            hit = null;
            VoxelRayTraversal traversal = new(start, end, maximumDistance: 1000f);
            Ray3 ray = traversal.Ray;
            TerrainUpdater updater = subsystem?.TerrainUpdater;
            Point3? lastSection = null;
            while (traversal.MoveNext()) {
                Point3 cell = traversal.Cell;
                if (updater != null && Terrain.WorldHeight.ContainsCell(cell.Y)) {
                    Point3 section = VoxelChunk.GetChunkCoordinates(cell);
                    if (section != lastSection) {
                        bool ready = forMotion ? updater.IsCollisionSectionLoaded(section) : updater.IsLocalSectionLoaded(section);
                        if (!ready) {
                            return false;
                        }
                        lastSection = section;
                    }
                }
                long value = terrain.GetCellValue(cell.X, cell.Y, cell.Z);
                int contents = Terrain.ExtractContents(value);
                if (skipAirBlocks && contents == BuiltInBlocks.Air) {
                    continue;
                }

                // 保留整数格坐标的低位，避免大坐标下相邻格落在同一浮点位置。
                Vector3 localOrigin = new(
                    (float)((double)ray.Position.X - cell.X),
                    (float)((double)ray.Position.Y - cell.Y),
                    (float)((double)ray.Position.Z - cell.Z));
                Ray3 localRay = new(localOrigin, ray.Direction);
                Block block = registry.Blocks[contents];
                float? distance = BlockCollision.Raycast(block, localRay, subsystem, value,
                    useInteractionBoxes, out int boxIndex, out BoundingBox box);
                if (distance is not float hitDistance || !(hitDistance <= traversal.Length) || (action != null && !action(value, hitDistance))) {
                    continue;
                }

                if (forMotion && !block.IsCollidable_(value)) {
                    continue;
                }
                Vector3 localHit = localRay.Position + ray.Direction * hitDistance;
                hit = new TerrainRaycastResult {
                    Ray = ray,
                    Value = value,
                    CellFace = new CellFace(cell, GetHitFace(localHit, box)),
                    CollisionBoxIndex = boxIndex,
                    Distance = hitDistance
                };
                return true;
            }
            return true;
        }

        static int GetHitFace(Vector3 point, BoundingBox box) {
            float nearest = MathF.Abs(point.X - box.Min.X);
            int face = 3;
            CheckFace(point.X - box.Max.X, 1);
            CheckFace(point.Y - box.Min.Y, 5);
            CheckFace(point.Y - box.Max.Y, 4);
            CheckFace(point.Z - box.Min.Z, 2);
            CheckFace(point.Z - box.Max.Z, 0);
            return face;

            void CheckFace(float offset, int candidate) {
                float distance = MathF.Abs(offset);
                if (distance < nearest) {
                    nearest = distance;
                    face = candidate;
                }
            }
        }
    }
}
