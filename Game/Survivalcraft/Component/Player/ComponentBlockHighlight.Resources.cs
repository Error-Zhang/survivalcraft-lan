using Engine;
using Engine.Graphics;

namespace Game {
    public partial class ComponentBlockHighlight {
        Shader m_shader;
        Geometry m_geometry;
        CellFace m_geometryFace;
        long m_geometryValue;
        bool m_disposed;

        public Point3? NearbyEditableCell {
            get {
                if (m_highlightRaycastResult is TerrainRaycastResult hit && hit.Distance < 3f
                    && TryReadTerrainHit(hit, out long value) && GetBlock(value).IsEditable_(value)) {
                    return hit.CellFace.Point;
                }
                return null;
            }
        }

        Block GetBlock(long value) => m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(value)];

        internal bool TryGetTerrainHit(out TerrainRaycastResult result, out long value) {
            if (m_highlightRaycastResult is TerrainRaycastResult hit && TryReadTerrainHit(hit, out value)) {
                result = hit;
                return true;
            }
            result = default;
            value = 0;
            return false;
        }

        bool TryReadTerrainHit(TerrainRaycastResult result, out long value) {
            // 光照更新不改变命中对象。方块编号和状态仍须与射线采样一致。
            return TryReadBlock(result.CellFace.Point, out value) && Terrain.ReplaceLight(value, 0) == Terrain.ReplaceLight(result.Value, 0);
        }

        internal bool TryReadDigTarget(CellFace face, out long value) {
            return m_highlightRaycastResult is TerrainRaycastResult hit && hit.CellFace.Point == face.Point
                ? TryReadTerrainHit(hit, out value)
                : TryReadBlock(face.Point, out value);
        }

        bool TryReadBlock(Point3 point, out long value) {
            value = 0;
            return !m_disposed && m_subsystemTerrain.TerrainUpdater.TryGetResidentCell(point, out value)
                && Terrain.ExtractContents(value) != BuiltInBlocks.Air;
        }

        internal Geometry GetOrBuildGeometry(TerrainRaycastResult hit, long value, Texture2D texture) {
            if (m_disposed || texture == null) {
                return null;
            }
            CellFace face = hit.CellFace;
            if (m_geometry != null && face == m_geometryFace && value == m_geometryValue && texture == m_geometry.DefaultTexture) {
                return m_geometry;
            }

            Geometry candidate = new(texture);
            try {
                GetBlock(value).GenerateTerrainVertices(m_subsystemTerrain.BlockGeometryGenerator, candidate, value, face.X, face.Y, face.Z);
            }
            catch {
                candidate.Dispose();
                throw;
            }
            if (!TryReadTerrainHit(hit, out long current) || current != value) {
                candidate.Dispose();
                return null;
            }

            // 成功完成后才替换原缓存。新网格构建失败时仍可复用旧目标的资源。
            Geometry previous = m_geometry;
            m_geometry = candidate;
            m_geometryFace = face;
            m_geometryValue = value;
            previous?.Dispose();
            return candidate;
        }

        public override void Dispose() {
            if (m_disposed) {
                return;
            }
            m_disposed = true;
            m_highlightRaycastResult = null;
            try {
                Utilities.Dispose(ref m_shader);
            }
            finally {
                Utilities.Dispose(ref m_geometry);
                m_primitivesRenderer3D.Clear();
            }
        }
    }
}