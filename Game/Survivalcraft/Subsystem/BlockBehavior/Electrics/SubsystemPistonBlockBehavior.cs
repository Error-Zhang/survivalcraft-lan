using Engine;

using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("PistonBlockBehavior")]
    public class SubsystemPistonBlockBehavior : SubsystemBlockBehavior, IUpdateable {
        public class QueuedAction {
            public int StoppedFrame = -1;

            public bool Stop;

            public int? Move;

            internal long MoveVersion;
            internal long StopVersion;
        }

        public SubsystemTime m_subsystemTime;

        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemAudio m_subsystemAudio;

        public SubsystemMovingBlocks m_subsystemMovingBlocks;

        public SubsystemPlayers m_subsystemPlayers;

        public bool m_allowPistonHeadRemove;

        readonly Dictionary<Point3, QueuedAction> m_actions = [];

        readonly record struct PendingAction(Point3 Position, QueuedAction Action, long MoveVersion, long StopVersion);

        readonly List<PendingAction> m_pendingActions = [];
        bool m_processingActions;

        public DynamicArray<MovingBlock> m_movingBlocks = [];

        public const string IdString = "Piston";

        public const int PistonMaxMovedBlocks = 8;

        public const int PistonMaxExtension = 8;

        public const int PistonMaxSpeedSetting = 3;

        public UpdateOrder UpdateOrder => m_subsystemMovingBlocks.UpdateOrder + 1;

        internal int QueuedActionCountForTesting => m_actions.Count;

        internal QueuedAction GetQueuedActionForTesting(Point3 position) =>
            m_actions.TryGetValue(position, out QueuedAction action) ? action : null;

        public void AdjustPiston(Point3 position, int length) {
            if (!m_actions.TryGetValue(position, out QueuedAction value)) {
                value = new QueuedAction();
                m_actions[position] = value;
            }
            value.Move = length;
            value.MoveVersion++;
        }

        public virtual void Update(float dt) {
            if (m_subsystemTime.PeriodicGameTimeEvent(0.125, 0.0)) {
                ProcessQueuedActions();
            }
            UpdateMovableBlocks();
        }

        public override bool OnEditInventoryItem(IInventory inventory, int slotIndex, ComponentPlayer componentPlayer) {
            if (componentPlayer.DragHostWidget.IsDragInProgress) {
                return false;
            }
            long value = inventory.GetSlotValue(slotIndex);
            int count = inventory.GetSlotCount(slotIndex);
            int data = Terrain.ExtractData(value);
            DialogsManager.ShowDialog(
                componentPlayer.GuiWidget,
                new EditPistonDialog(
                    data,
                    delegate (int newData) {
                        long num = Terrain.ReplaceData(value, newData);
                        if (num != value) {
                            if (!NetworkManager.IsClientRunning) {
                                inventory.RemoveSlotItems(slotIndex, count);
                                inventory.AddSlotItems(slotIndex, num, count);
                            }
                            ModsManager.HookAction("OnNetworkPistonItemEdited", loader => loader.OnNetworkPistonItemEdited(this, inventory.Id, slotIndex, newData));
                        }
                    }
                )
            );
            return true;
        }

        public override bool OnEditBlock(int x, int y, int z, long value, ComponentPlayer componentPlayer) {
            int contents = Terrain.ExtractContents(value);
            int data = Terrain.ExtractData(value);
            DialogsManager.ShowDialog(
                componentPlayer.GuiWidget,
                new EditPistonDialog(
                    data,
                    delegate (int newData) {
                        if (newData != data
                            && SubsystemTerrain.Terrain.GetCellContents(x, y, z) == contents) {
                            var cell = new CellFace(x, y, z, 0);
                            if (!NetworkManager.IsClientRunning) {
                                long newValue = Terrain.ReplaceData(value, newData);
                                SubsystemTerrain.ChangeCell(x, y, z, newValue);
                            }
                            ModsManager.HookAction("OnNetworkPistonBlockEdited", loader => loader.OnNetworkPistonBlockEdited(this, cell, newData));
                        }
                    }
                )
            );
            return true;
        }

        public override void OnBlockRemoved(long value, long newValue, int x, int y, int z) {
            Point3 source = new(x, y, z);
            int contents = Terrain.ExtractContents(value);
            int data = Terrain.ExtractData(value);
            if (contents == Registry.BuiltIn.Piston) {
                StopPiston(source);
                RemovePistonLink(source, PistonBlock.GetFace(data), forward: true);
            }
            else if (contents == Registry.BuiltIn.PistonHead && !m_allowPistonHeadRemove) {
                int face = PistonHeadBlock.GetFace(data);
                RemovePistonLink(source, face, forward: true);
                RemovePistonLink(source, face, forward: false);
            }
        }

        readonly record struct PistonLink(Point3 Source, Point3 Neighbor, int Face, bool IsForward);

        readonly List<PistonLink> m_pendingLinks = [];
        readonly List<PistonLink> m_linkSnapshot = [];

        void RemovePistonLink(Point3 source, int face, bool forward) {
            int direction = forward ? face : CellFace.OppositeFace(face);
            if (!new CellFace(source, direction).TryGetAdjacentPoint(out Point3 neighbor)) {
                return;
            }
            PistonLink link = new(source, neighbor, face, forward);
            if (!TryRemovePistonLink(link) && !m_pendingLinks.Contains(link)) {
                m_pendingLinks.Add(link);
            }
        }

        bool TryRemovePistonLink(in PistonLink link) {
            TerrainUpdater updater = m_subsystemTerrain.TerrainUpdater;
            if (!updater.TryGetResidentCell(link.Source, out long source) || !updater.TryGetResidentCell(link.Neighbor, out long neighbor)) {
                return false;
            }
            // 等待期间可能已在原位建回活塞。仅清理仍然断开的连接。
            if (!IsPistonLink(source, link.Face, includeBase: true) && IsPistonLink(neighbor, link.Face, includeBase: !link.IsForward)) {
                if (!m_subsystemTerrain.TryDestroyCell(0, link.Neighbor, 0, noDrop: false, noParticleSystem: false, expectedValue: neighbor)
                    && !updater.TryGetResidentCell(link.Neighbor, out _)) {
                    return false;
                }
            }
            return true;
        }

        bool IsPistonLink(long value, int face, bool includeBase) {
            int contents = Terrain.ExtractContents(value);
            int data = Terrain.ExtractData(value);
            return contents == Registry.BuiltIn.PistonHead && PistonHeadBlock.GetFace(data) == face
                || includeBase && contents == Registry.BuiltIn.Piston && PistonBlock.GetFace(data) == face;
        }

        void ProcessPistonLinks() {
            m_linkSnapshot.AddRange(m_pendingLinks);
            m_pendingLinks.Clear();
            try {
                foreach (PistonLink link in m_linkSnapshot) {
                    if (!TryRemovePistonLink(link) && !m_pendingLinks.Contains(link)) {
                        m_pendingLinks.Add(link);
                    }
                }
            }
            finally {
                m_linkSnapshot.Clear();
            }
        }

        public override void OnChunkDiscarding(TerrainColumn chunk) {
            BoundingBox boundingBox = new(chunk.BoundingBox.Min - new Vector3(16f), chunk.BoundingBox.Max + new Vector3(16f));
            DynamicArray<IMovingBlockSet> dynamicArray = new();
            m_subsystemMovingBlocks.FindMovingBlocks(boundingBox, false, dynamicArray);
            foreach (IMovingBlockSet item in dynamicArray) {
                if (item.Id == "Piston") {
                    StopPiston((Point3)item.Tag);
                }
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            m_subsystemMovingBlocks = Project.FindSubsystem<SubsystemMovingBlocks>(true);
            m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(true);
            m_subsystemMovingBlocks.Stopped += MovingBlocksStopped;
            m_subsystemMovingBlocks.CollidedWithTerrain += MovingBlocksCollidedWithTerrain;
        }

        public void ProcessQueuedActions() {
            if (m_processingActions) {
                return;
            }

            m_processingActions = true;
            try {
                foreach ((Point3 position, QueuedAction action) in m_actions) {
                    m_pendingActions.Add(new PendingAction(position, action, action.MoveVersion, action.StopVersion));
                }
                ProcessPistonLinks();
                ProcessStoppedPistons();
                ProcessPistonMovements();
            }
            finally {
                m_pendingActions.Clear();
                m_processingActions = false;
            }
        }

        void ProcessStoppedPistons() {
            TerrainUpdater updater = m_subsystemTerrain.TerrainUpdater;
            foreach ((Point3 position, QueuedAction action, long moveVersion, long stopVersion) in m_pendingActions) {
                if (!IsCurrentAction(position, action) || action.StopVersion != stopVersion
                    || !updater.TryGetResidentCell(position, out long baseValue)) {
                    continue;
                }

                bool pistonPresent = Terrain.ExtractContents(baseValue) == Registry.BuiltIn.Piston;
                if (!pistonPresent || action.Stop) {
                    bool stopped = TryStopPiston(position, baseValue);
                    // 回调可能追加同一位置的新行程或停止请求，旧批次只确认自己处理的请求。
                    if (action.StopVersion == stopVersion) {
                        action.Stop = !stopped;
                        if (stopped) {
                            action.StoppedFrame = Time.FrameIndex;
                        }
                    }
                    if (!pistonPresent && action.MoveVersion == moveVersion) {
                        action.Move = null;
                    }
                }
            }
        }

        void ProcessPistonMovements() {
            foreach ((Point3 position, QueuedAction action, long moveVersion, _) in m_pendingActions) {
                if (!IsCurrentAction(position, action)) {
                    continue;
                }
                if (action.MoveVersion == moveVersion && action.Move is int length && !action.Stop && Time.FrameIndex != action.StoppedFrame
                    && m_subsystemMovingBlocks.FindMovingBlocks(IdString, position) == null && MovePiston(position, length)
                    && action.MoveVersion == moveVersion) {
                    action.Move = null;
                }
                if (!action.Move.HasValue && !action.Stop && IsCurrentAction(position, action)) {
                    m_actions.Remove(position);
                }
            }
        }

        bool IsCurrentAction(Point3 position, QueuedAction action) =>
            m_actions.TryGetValue(position, out QueuedAction current) && ReferenceEquals(action, current);

        public virtual void UpdateMovableBlocks() {
            foreach (IMovingBlockSet movingBlockSet in m_subsystemMovingBlocks.MovingBlockSetEnumerable) {
                if (movingBlockSet.Id == "Piston") {
                    Point3 point = (Point3)movingBlockSet.Tag;
                    long cellValue = m_subsystemTerrain.Terrain.GetCellValue(point.X, point.Y, point.Z);
                    if (Terrain.ExtractContents(cellValue) == Registry.BuiltIn.Piston) {
                        int data = Terrain.ExtractData(cellValue);
                        PistonMode mode = PistonBlock.GetMode(data);
                        int face = PistonBlock.GetFace(data);
                        Point3 p = CellFace.FaceToPoint3(face);
                        int num = int.MaxValue;
                        foreach (MovingBlock block in movingBlockSet.Blocks) {
                            num = MathUtils.Min(num, block.Offset.X * p.X + block.Offset.Y * p.Y + block.Offset.Z * p.Z);
                        }
                        float num2 = movingBlockSet.Position.X * p.X + movingBlockSet.Position.Y * p.Y + movingBlockSet.Position.Z * p.Z;
                        float num3 = point.X * p.X + point.Y * p.Y + point.Z * p.Z;
                        if (num2 > num3) {
                            if (num + num2 - num3 > 1f) {
                                movingBlockSet.SetBlock(
                                    p * (num - 1),
                                    Terrain.MakeBlockValue(
                                        Registry.BuiltIn.PistonHead,
                                        0,
                                        PistonHeadBlock.SetFace(PistonHeadBlock.SetIsShaft(PistonHeadBlock.SetMode(0, mode), true), face)
                                    )
                                );
                            }
                        }
                        else if (num2 < num3
                            && num + num2 - num3 <= 0f) {
                            movingBlockSet.SetBlock(p * num, 0);
                        }
                    }
                }
            }
        }

        public static void GetSpeedAndSmoothness(int pistonSpeed, out float speed, out Vector2 smoothness) {
            switch (pistonSpeed) {
                default:
                    speed = 5f;
                    smoothness = new Vector2(0f, 0.5f);
                    break;
                case 1:
                    speed = 4.5f;
                    smoothness = new Vector2(0.6f, 0.6f);
                    break;
                case 2:
                    speed = 4f;
                    smoothness = new Vector2(0.9f, 0.9f);
                    break;
                case 3:
                    speed = 3.5f;
                    smoothness = new Vector2(1.2f, 1.2f);
                    break;
            }
        }

        public bool MovePiston(Point3 position, int length) {
            TerrainUpdater updater = m_subsystemTerrain.TerrainUpdater;
            if (!updater.TryGetResidentCell(position, out long baseValue)) {
                return false;
            }
            if (Terrain.ExtractContents(baseValue) != Registry.BuiltIn.Piston) {
                return true;
            }

            int data = Terrain.ExtractData(baseValue);
            int face = PistonBlock.GetFace(data);
            PistonMode mode = PistonBlock.GetMode(data);
            int maxExtension = PistonBlock.GetMaxExtension(data);
            int pullCount = PistonBlock.GetPullCount(data);
            int speed = PistonBlock.GetSpeed(data);
            Point3 point = CellFace.FaceToPoint3(face);
            length = Math.Clamp(length, 0, maxExtension + 1);
            int num = 0;
            m_movingBlocks.Clear();
            Point3 offset = point;
            MovingBlock item;
            while (m_movingBlocks.Count < PistonMaxExtension) {
                if (!updater.TryGetResidentCell(position + offset, out long cellValue)) {
                    return false;
                }
                int num2 = Terrain.ExtractContents(cellValue);
                int face2 = PistonHeadBlock.GetFace(Terrain.ExtractData(cellValue));
                if (num2 != Registry.BuiltIn.PistonHead
                    || face2 != face) {
                    break;
                }
                DynamicArray<MovingBlock> movingBlocks = m_movingBlocks;
                item = new MovingBlock { Offset = offset, Value = cellValue };
                movingBlocks.Add(item);
                offset += point;
                num++;
            }
            if (length > num) {
                DynamicArray<MovingBlock> movingBlocks2 = m_movingBlocks;
                item = new MovingBlock {
                    Offset = Point3.Zero,
                    Value = Terrain.MakeBlockValue(
                        Registry.BuiltIn.PistonHead,
                        0,
                        PistonHeadBlock.SetFace(PistonHeadBlock.SetMode(PistonHeadBlock.SetIsShaft(0, num > 0), mode), face)
                    )
                };
                movingBlocks2.Add(item);
                int num3 = 0;
                while (num3 < PistonMaxMovedBlocks) {
                    if (!updater.TryGetResidentCell(position + offset, out long cellValue2)) {
                        return false;
                    }
                    if (!IsBlockMovable(cellValue2, face, position.Y + offset.Y, out bool isEnd)) {
                        break;
                    }
                    DynamicArray<MovingBlock> movingBlocks3 = m_movingBlocks;
                    item = new MovingBlock { Offset = offset, Value = cellValue2 };
                    movingBlocks3.Add(item);
                    num3++;
                    offset += point;
                    if (isEnd) {
                        break;
                    }
                }
                if (!updater.TryGetResidentCell(position + offset, out long destinationValue)) {
                    return false;
                }
                if (!IsBlockBlocking(destinationValue)) {
                    GetSpeedAndSmoothness(speed, out float speed2, out Vector2 smoothness);
                    Point3 p = position + (length - num) * point;
                    IMovingBlockSet movingBlockSet = m_subsystemMovingBlocks.AddMovingBlockSet(
                        new Vector3(position) + 0.01f * new Vector3(point),
                        new Vector3(p),
                        speed2,
                        0f,
                        0f,
                        smoothness,
                        m_movingBlocks,
                        "Piston",
                        position,
                        true
                    );
                    if (movingBlockSet != null) {
                        m_allowPistonHeadRemove = true;
                        try {
                            foreach (MovingBlock movingBlock in m_movingBlocks) {
                                if (movingBlock.Offset != Point3.Zero) {
                                    m_subsystemTerrain.ChangeCell(
                                        position.X + movingBlock.Offset.X,
                                        position.Y + movingBlock.Offset.Y,
                                        position.Z + movingBlock.Offset.Z,
                                        0,
                                        true,
                                        movingBlock
                                    );
                                }
                            }
                        }
                        finally {
                            m_allowPistonHeadRemove = false;
                        }
                        m_subsystemTerrain.ChangeCell(
                            position.X,
                            position.Y,
                            position.Z,
                            Terrain.MakeBlockValue(Registry.BuiltIn.Piston, 0, PistonBlock.SetIsExtended(data, true))
                        );
                        m_subsystemAudio.PlaySound("Audio/Piston", 1f, 0f, new Vector3(position), 2f, true);
                    }
                }
                return false;
            }
            if (length < num) {
                if (mode != 0) {
                    int num4 = 0;
                    for (int i = 0; i < pullCount + 1; i++) {
                        if (!updater.TryGetResidentCell(position + offset, out long cellValue3)) {
                            return false;
                        }
                        if (!IsBlockMovable(cellValue3, face, position.Y + offset.Y, out bool isEnd2)) {
                            break;
                        }
                        DynamicArray<MovingBlock> movingBlocks4 = m_movingBlocks;
                        item = new MovingBlock { Offset = offset, Value = cellValue3 };
                        movingBlocks4.Add(item);
                        offset += point;
                        num4++;
                        if (isEnd2) {
                            break;
                        }
                    }
                    if (mode == PistonMode.StrictPulling
                        && num4 < pullCount + 1) {
                        return false;
                    }
                }
                GetSpeedAndSmoothness(speed, out float speed3, out Vector2 smoothness2);
                float s = length == 0 ? 0.01f : 0f;
                Vector3 targetPosition = new Vector3(position) + (length - num) * new Vector3(point) + s * new Vector3(point);
                IMovingBlockSet movingBlockSet = m_subsystemMovingBlocks.AddMovingBlockSet(
                    new Vector3(position),
                    targetPosition,
                    speed3,
                    0f,
                    0f,
                    smoothness2,
                    m_movingBlocks,
                    "Piston",
                    position,
                    true
                );
                if (movingBlockSet != null) {
                    m_allowPistonHeadRemove = true;
                    try {
                        foreach (MovingBlock movingBlock2 in m_movingBlocks) {
                            m_subsystemTerrain.ChangeCell(
                                position.X + movingBlock2.Offset.X,
                                position.Y + movingBlock2.Offset.Y,
                                position.Z + movingBlock2.Offset.Z,
                                0,
                                true,
                                movingBlock2
                            );
                        }
                    }
                    finally {
                        m_allowPistonHeadRemove = false;
                    }
                    m_subsystemAudio.PlaySound("Audio/Piston", 1f, 0f, new Vector3(position), 2f, true);
                }
                return false;
            }
            return true;
        }

        public void StopPiston(Point3 position) {
            if (m_subsystemMovingBlocks.FindMovingBlocks(IdString, position) is IMovingBlockSet blockSet
                && (!m_subsystemTerrain.TerrainUpdater.TryGetResidentCell(position, out long baseValue) || !TryStopPiston(position, baseValue))) {
                blockSet.Stop();
                QueueStop(position);
            }
        }

        private bool TryStopPiston(Point3 position, long baseValue) {
            IMovingBlockSet blockSet = m_subsystemMovingBlocks.FindMovingBlocks(IdString, position);
            if (blockSet == null) {
                return true;
            }

            Point3 stopCell = new((int)MathF.Round(blockSet.Position.X), (int)MathF.Round(blockSet.Position.Y), (int)MathF.Round(blockSet.Position.Z));
            TerrainUpdater updater = m_subsystemTerrain.TerrainUpdater;
            bool pistonPresent = Terrain.ExtractContents(baseValue) == Registry.BuiltIn.Piston;
            foreach (MovingBlock block in blockSet.Blocks) {
                Point3 destination = stopCell + block.Offset;
                bool isHead = Terrain.ExtractContents(block.Value) == Registry.BuiltIn.PistonHead;
                if (destination != position && (pistonPresent || !isHead) && !updater.TryGetResidentCell(destination, out _)) {
                    return false;
                }
            }

            bool isExtended = false;
            m_subsystemMovingBlocks.RemoveMovingBlockSet(blockSet);
            foreach (MovingBlock block in blockSet.Blocks) {
                Point3 destination = stopCell + block.Offset;
                bool isHead = Terrain.ExtractContents(block.Value) == Registry.BuiltIn.PistonHead;
                if (destination != position && (pistonPresent || !isHead)) {
                    m_subsystemMovingBlocks.AddTerrainBlock(destination.X, destination.Y, destination.Z, block.Value, block);
                    isExtended |= isHead;
                }
            }
            if (pistonPresent) {
                int data = PistonBlock.SetIsExtended(Terrain.ExtractData(baseValue), isExtended);
                m_subsystemTerrain.ChangeCell(position.X, position.Y, position.Z, Terrain.MakeBlockValue(Registry.BuiltIn.Piston, 0, data));
            }
            return true;
        }

        public void MovingBlocksCollidedWithTerrain(IMovingBlockSet movingBlockSet, Point3 p) {
            if (movingBlockSet.Id != "Piston") {
                return;
            }
            Point3 point = (Point3)movingBlockSet.Tag;
            if (!m_subsystemTerrain.TerrainUpdater.TryGetResidentCell(point, out long cellValue)) {
                movingBlockSet.Stop();
                return;
            }
            if (Terrain.ExtractContents(cellValue) != Registry.BuiltIn.Piston) {
                return;
            }
            Point3 point2 = CellFace.FaceToPoint3(PistonBlock.GetFace(Terrain.ExtractData(cellValue)));
            int num = p.X * point2.X + p.Y * point2.Y + p.Z * point2.Z;
            int num2 = point.X * point2.X + point.Y * point2.Y + point.Z * point2.Z;
            if (num > num2) {
                long collidedCellValue = SubsystemTerrain.Terrain.GetCellValue(p.X, p.Y, p.Z);
                if (IsBlockBlocking(collidedCellValue)) {
                    movingBlockSet.Stop();
                }
                else {
                    SubsystemTerrain.DestroyCell(
                        0,
                        p.X,
                        p.Y,
                        p.Z,
                        0,
                        false,
                        IsFluidBlock(collidedCellValue)
                    );
                }
            }
        }

        public void MovingBlocksStopped(IMovingBlockSet movingBlockSet) {
            if (movingBlockSet.Id == IdString && movingBlockSet.Tag is Point3 position) {
                QueueStop(position);
            }
        }

        private void QueueStop(Point3 position) {
            if (!m_actions.TryGetValue(position, out QueuedAction action)) {
                action = new QueuedAction();
                m_actions.Add(position, action);
            }
            action.Stop = true;
            action.StopVersion++;
        }

        public bool IsBlockMovable(long value, int pistonFace, int y, out bool isEnd) {
            Block block = Registry.Blocks[Terrain.ExtractContents(value)];
            if (block is IPistonMovable movable) {
                return movable.IsMovableByPiston(value, pistonFace, y, out isEnd);
            }
            isEnd = false;
            return !block.IsNonDuplicable_(value) && block.IsCollidable_(value);
        }

        public bool IsBlockBlocking(long value) => Registry.Blocks[Terrain.ExtractContents(value)].IsCollidable_(value);

        public bool IsFluidBlock(long value) => Registry.FluidBlocks[Terrain.ExtractContents(value)] != null;
    }
}



