using Engine;

namespace Game {
    public class PathfindingResult {
        public enum SearchStatus {
            NotStarted,
            Pending,
            Succeeded,
            Failed,
            Declined,
            Cancelled
        }

        int m_status;

        public SearchStatus Status => (SearchStatus)Volatile.Read(ref m_status);
        public bool IsCompleted => Status >= SearchStatus.Succeeded;
        public bool IsInProgress => Status == SearchStatus.Pending;
        public float PathCost { get; private set; }
        public int PositionsChecked { get; private set; }
        public Exception Error { get; private set; }
        public DynamicArray<Vector3> Path { get; } = [];

        internal bool TryBegin() {
            while (true) {
                int status = Volatile.Read(ref m_status);
                if (status == (int)SearchStatus.Pending) {
                    return false;
                }
                if (Interlocked.CompareExchange(ref m_status, (int)SearchStatus.Pending, status) == status) {
                    return true;
                }
            }
        }

        internal void Complete(SearchStatus status, float pathCost = 0f, int positionsChecked = 0, Exception error = null) {
            if (status != SearchStatus.Succeeded) {
                Path.Clear();
            }
            PathCost = pathCost;
            PositionsChecked = positionsChecked;
            Error = error;
            // 最后发布状态，让读取完成状态的线程同时看到路径和统计数据。
            Volatile.Write(ref m_status, (int)status);
        }
    }
}
