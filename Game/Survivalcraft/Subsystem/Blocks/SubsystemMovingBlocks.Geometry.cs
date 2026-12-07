using Engine;
using Engine.Voxels;

namespace Game;

public partial class SubsystemMovingBlocks {
    public void GenerateGeometry(MovingBlockSet movingBlockSet) {
        Point3 anchor = new(
            SnapGeometryCoordinate(movingBlockSet.Position.X, movingBlockSet.CurrentVelocity.X),
            SnapGeometryCoordinate(movingBlockSet.Position.Y, movingBlockSet.CurrentVelocity.Y),
            SnapGeometryCoordinate(movingBlockSet.Position.Z, movingBlockSet.CurrentVelocity.Z));
        if (anchor == movingBlockSet.GeometryGenerationPosition) {
            return;
        }

        Box box = movingBlockSet.Box;
        Point3 boxOffset = new(box.Left, box.Top, box.Near);
        Point3 origin = anchor + boxOffset;
        int height = Math.Min(box.Height, TerrainColumn.Height - 2);
        BlockGeometryGenerator generator = GetCanvasGenerator();
        Terrain canvas = generator.Terrain;
        BlockRegistrySnapshot registry = m_subsystemTerrain.RuntimeServices.BlockRegistry;
        PrepareCanvas(canvas, origin, box.Width, height, box.Depth, registry);

        foreach (MovingBlock block in movingBlockSet.Blocks) {
            Point3 local = block.Offset - boxOffset + new Point3(1);
            local.Y += origin.Y;
            if (canvas.IsCellValid(local)) {
                int light = canvas.GetCellLightFast(local.X, local.Y, local.Z);
                canvas.SetCellValueFast(local.X, local.Y, local.Z, Terrain.ReplaceLight(block.Value, light));
            }
        }

        generator.ResetCache();
        movingBlockSet.Geometry.ClearGeometry();
        int firstY = Math.Max(origin.Y + 1, 1);
        int lastY = Math.Min(origin.Y + height, TerrainColumn.HeightMinusOne - 1);
        for (int x = 1; x <= box.Width; x++) {
            for (int y = firstY; y <= lastY; y++) {
                for (int z = 1; z <= box.Depth; z++) {
                    long value = canvas.GetCellValueFast(x, y, z);
                    int blockId = Terrain.ExtractContents(value);
                    if (blockId != BuiltInBlocks.Air) {
                        registry.Blocks[blockId].GenerateTerrainVertices(generator, movingBlockSet.Geometry, value, x, y, z);
                    }
                }
            }
        }
        movingBlockSet.GeometryOffset = new Vector3(boxOffset) + new Vector3(0f, -origin.Y, 0f) - new Vector3(1f);
        movingBlockSet.GeometryGenerationPosition = anchor;
    }

    static int SnapGeometryCoordinate(float coordinate, float velocity) =>
        (int)(velocity > 0 ? MathF.Floor(coordinate) : MathF.Ceiling(coordinate));

    BlockGeometryGenerator GetCanvasGenerator() {
        if (m_blockGeometryGenerator is BlockGeometryGenerator existing) {
            return existing;
        }

        Terrain canvas = new();
        SubsystemFurnitureBlockBehavior furniture = Project.FindSubsystem<SubsystemFurnitureBlockBehavior>(true);
        SubsystemPalette palette = Project.FindSubsystem<SubsystemPalette>(true);
        BlockGeometryGenerator custom = null;
        ModsManager.HookAction(nameof(ModLoader.OnBlockGeometryGeneratorCreated), loader => {
            loader.OnBlockGeometryGeneratorCreated(m_subsystemTerrain, canvas, null, furniture, null, palette, ref custom);
            return false;
        });
        m_blockGeometryGenerator = custom ?? new BlockGeometryGenerator(canvas, m_subsystemTerrain, null, furniture, null, palette);
        return m_blockGeometryGenerator;
    }

    void PrepareCanvas(Terrain canvas, Point3 origin, int width, int height, int depth, BlockRegistrySnapshot registry) {
        // 先准备图元四周的整格边界，再写入采样值。边界可能跨越任何数量的地形列。
        int lastColumnX = (width + 1) >> TerrainColumn.SizeBits;
        int lastColumnZ = (depth + 1) >> TerrainColumn.SizeBits;
        for (int columnX = 0; columnX <= lastColumnX; columnX++) {
            for (int columnZ = 0; columnZ <= lastColumnZ; columnZ++) {
                if (canvas.GetColumnAtCoords(columnX, columnZ) == null) {
                    canvas.AllocateColumn(columnX, columnZ);
                }
            }
        }

        Terrain world = m_subsystemTerrain.Terrain;
        canvas.SeasonTemperature = world.SeasonTemperature;
        canvas.SeasonHumidity = world.SeasonHumidity;
        int bottom = Math.Max(origin.Y, 0);
        int top = Math.Min(origin.Y + height + 1, TerrainColumn.HeightMinusOne);
        if (bottom > top) {
            return;
        }

        Span<long> values = stackalloc long[TerrainColumn.Height];
        values = values[..(top - bottom + 1)];
        bool useWorldColumns = world.GetType() == typeof(Terrain);
        bool useCanvasColumns = canvas.GetType() == typeof(Terrain);
        for (int x = 0; x <= width + 1; x++) {
            int worldX = origin.X + x - 1;
            for (int z = 0; z <= depth + 1; z++) {
                int worldZ = origin.Z + z - 1;
                int shaft = useWorldColumns
                    ? ReadCanvasShaft(world.GetColumnAtCell(worldX, worldZ), worldX & TerrainColumn.SizeMinusOne,
                        worldZ & TerrainColumn.SizeMinusOne, bottom - 1, values)
                    : ReadCustomShaft(world, worldX, worldZ, bottom - 1, values);
                TerrainColumn destination = useCanvasColumns ? canvas.GetColumnAtCell(x, z) : null;
                int localX = x & TerrainColumn.SizeMinusOne;
                int localZ = z & TerrainColumn.SizeMinusOne;
                int temperature = Terrain.ExtractTemperature(shaft);
                int humidity = Terrain.ExtractHumidity(shaft);
                if (useCanvasColumns) {
                    destination.SetTemperatureFast(localX, localZ, temperature);
                    destination.SetHumidityFast(localX, localZ, humidity);
                }
                else {
                    canvas.SetTemperature(x, z, temperature);
                    canvas.SetHumidity(x, z, humidity);
                }
                for (int index = 0; index < values.Length; index++) {
                    long cell = values[index];
                    int strength = registry.Blocks[Terrain.ExtractContents(cell)].GetShadowStrength(cell);
                    long shadow = Terrain.MakeBlockValue(registry.BuiltIn.Shadow, Terrain.ExtractLight(cell), ShadowBlock.SetShadowStrength(0, strength));
                    int y = bottom + index;
                    if (useCanvasColumns) {
                        destination.SetCellValueFast(localX, y, localZ, shadow);
                    }
                    else if (canvas.IsCellValid(x, y, z)) {
                        canvas.SetCellValueFast(x, y, z, shadow);
                    }
                }
            }
        }
    }

    static int ReadCustomShaft(Terrain world, int x, int z, int bottom, Span<long> values) {
        for (int index = 0; index < values.Length; index++) {
            values[index] = world.GetCellValue(x, bottom + index, z);
        }
        return world.GetShaftValue(x, z);
    }

    static int ReadCanvasShaft(TerrainColumn column, int x, int z, int bottom, Span<long> values) {
        values.Clear();
        if (column == null) {
            return 0;
        }
        lock (column.SectionMutationLock) {
            uint resident = TerrainUpdater.GetCollisionSectionMask(column);
            for (int index = Math.Max(-bottom, 0); index < values.Length; index++) {
                int y = bottom + index;
                if ((resident & (1u << (y >> VoxelChunk.SizeBits))) != 0) {
                    values[index] = column.GetCellValueFast(x, y, z);
                }
            }
            return column.GetShaftValueFast(x, z);
        }
    }
}
