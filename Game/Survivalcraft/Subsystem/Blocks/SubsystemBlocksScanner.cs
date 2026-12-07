using System.Numerics;
using Engine;
using Engine.Voxels;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("BlocksScanner")]
    public class SubsystemBlocksScanner : Subsystem, IUpdateable {
        const int ShaftsPerColumn = TerrainColumn.Size * TerrainColumn.Size;
        const uint AllSections = (1u << TerrainColumn.SlicesCount) - 1;

        public float ScanPeriod = 60f;

        public SubsystemPollableBlockBehavior[][] m_pollableBehaviorsByContents;

        public Point2 m_pollChunkCoordinates;

        public int m_pollX;

        public int m_pollZ;

        public int m_pollPass;

        public float m_pollShaftsCount;

        public SubsystemTime m_subsystemTime;

        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemBlockBehaviors m_subsystemBlockBehaviors;

        /// <summary>
        ///     每帧会进行多少xz格的方块检查
        /// </summary>
        public float MaxShaftsToPollPerFrame = 500f;

        public UpdateOrder UpdateOrder => UpdateOrder.BlocksScanner;

        // 每次访问地形列完成时通知一次，跳过未生成的列也占用一次扫描节拍。
        public virtual Action<TerrainColumn> ScanningChunkCompleted { get; set; }

        public virtual void Update(float dt) {
            if (NetworkManager.IsClientRunning) {
                return;
            }
            Terrain terrain = m_subsystemTerrain.Terrain;
            m_pollShaftsCount += terrain.AllocatedColumns.Length * ShaftsPerColumn * dt / ScanPeriod;
            m_pollShaftsCount = Math.Clamp(m_pollShaftsCount, 0f, MaxShaftsToPollPerFrame);
            TerrainColumn terrainChunk = terrain.LoopColumns(m_pollChunkCoordinates.X, m_pollChunkCoordinates.Y, false);
            if (terrainChunk == null) {
                return;
            }
            if (terrainChunk.Coords != m_pollChunkCoordinates) {
                m_pollChunkCoordinates = terrainChunk.Coords;
                m_pollX = 0;
                m_pollZ = 0;
            }
            while (m_pollShaftsCount >= 1f) {
                if (GetPollSectionMask(terrainChunk) == 0) {
                    m_pollShaftsCount -= ShaftsPerColumn;
                }
                else {
                    while (m_pollX < TerrainColumn.Size) {
                        while (m_pollZ < TerrainColumn.Size) {
                            if (m_pollShaftsCount < 1f) {
                                return;
                            }
                            m_pollShaftsCount -= 1f;
                            PollShaft(terrainChunk, m_pollX, m_pollZ);
                            m_pollZ++;
                        }
                        m_pollZ = 0;
                        m_pollX++;
                    }
                }
                m_pollX = 0;
                m_pollZ = 0;
                ScanningChunkCompleted?.Invoke(terrainChunk);
                terrainChunk = terrain.LoopColumns(terrainChunk.Coords.X, terrainChunk.Coords.Y, true, out bool hasLooped);
                if (terrainChunk == null) {
                    break;
                }
                if (hasLooped) {
                    m_pollPass++;
                }
                m_pollChunkCoordinates = terrainChunk.Coords;
            }
        }

        static uint GetPollSectionMask(TerrainColumn column) {
            if (column.Shafts == null) {
                return 0;
            }
            if (column.UsesLocalSectionStreaming) {
                return column.ResidentSectionMask & AllSections;
            }
            return column.State > TerrainColumnState.InvalidContents4 ? AllSections : 0;
        }

        bool HasPotentialPolls(VoxelChunk section) => section != null
            && (!section.TryGetUniformValue(out VoxelValue uniform)
                || (uniform.BlockId != BuiltInBlocks.Air && m_pollableBehaviorsByContents[uniform.BlockId].Length != 0));

        void PollShaft(TerrainColumn column, int localX, int localZ) {
            uint sections;
            lock (column.SectionMutationLock) {
                sections = GetPollSectionMask(column);
            }
            int x = column.Origin.X + localX;
            int z = column.Origin.Y + localZ;
            int firstCell = (localZ * TerrainColumn.Size + localX) * VoxelChunk.Size;
            while (sections != 0) {
                int sectionY = BitOperations.TrailingZeroCount(sections);
                uint sectionBit = 1u << sectionY;
                sections &= ~sectionBit;
                VoxelChunk section = column.GetStoredVoxelChunk(sectionY);
                if (!HasPotentialPolls(section)) {
                    continue;
                }

                for (int localY = 0; localY < VoxelChunk.Size; localY++) {
                    int index = firstCell + localY;
                    VoxelValue value = section.GetCell(index);
                    if (value.BlockId == BuiltInBlocks.Air || m_pollableBehaviorsByContents[value.BlockId].Length == 0) {
                        continue;
                    }

                    // 回调可以修改地形或同步更新，采样完成后立即释放分段锁。
                    lock (column.SectionMutationLock) {
                        if ((GetPollSectionMask(column) & sectionBit) == 0
                            || column.GetStoredVoxelChunk(sectionY) is not VoxelChunk current) {
                            break;
                        }
                        section = current;
                        value = section.GetCell(index);
                    }
                    if (value.BlockId == BuiltInBlocks.Air) {
                        continue;
                    }

                    int y = (sectionY << VoxelChunk.SizeBits) + localY;
                    foreach (SubsystemPollableBlockBehavior behavior in m_pollableBehaviorsByContents[value.BlockId]) {
                        try {
                            behavior.OnPoll((long)value.Packed, x, y, z, m_pollPass);
                        }
                        catch (Exception e) {
                            Log.Error(
                                $"{behavior} Poll {m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[value.BlockId]?.GetType().Name} {value.Packed} at ({x},{y},{z}) \n{e}"
                            );
                        }
                    }

                    // 回调可能换掉分段，继续扫描该高度之后的新数据。
                    if (localY == VoxelChunk.Size - 1) {
                        break;
                    }
                    VoxelChunk updated = column.GetStoredVoxelChunk(sectionY);
                    if (!ReferenceEquals(section, updated)) {
                        if (!HasPotentialPolls(updated)) {
                            break;
                        }
                        section = updated;
                    }
                }
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemBlockBehaviors = Project.FindSubsystem<SubsystemBlockBehaviors>(true);
            m_pollChunkCoordinates = valuesDictionary.GetValue<Point2>("PollChunkCoordinates");
            Point2 value = valuesDictionary.GetValue<Point2>("PollPoint");
            m_pollX = value.X;
            m_pollZ = value.Y;
            m_pollPass = valuesDictionary.GetValue<int>("PollPass");
            m_pollableBehaviorsByContents = new SubsystemPollableBlockBehavior[m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks.Length][];
            for (int i = 0; i < m_pollableBehaviorsByContents.Length; i++) {
                m_pollableBehaviorsByContents[i] = (from s in m_subsystemBlockBehaviors.GetBlockBehaviors(i)
                                                    where s is SubsystemPollableBlockBehavior
                                                    select (SubsystemPollableBlockBehavior)s).ToArray();
            }
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            valuesDictionary.SetValue("PollChunkCoordinates", m_pollChunkCoordinates);
            valuesDictionary.SetValue("PollPoint", new Point2(m_pollX, m_pollZ));
            valuesDictionary.SetValue("PollPass", m_pollPass);
        }
    }
}
