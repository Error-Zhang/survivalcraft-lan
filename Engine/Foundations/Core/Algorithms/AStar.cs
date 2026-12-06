namespace Engine.Algorithms;

public sealed class AStar<T> where T : notnull {
    readonly record struct Visit(T Position, int PreviousIndex, float Cost, float Heuristic, int DiscoveryOrder);

    sealed class DictionaryStorage : IAStarStorage<T> {
        readonly Dictionary<T, int> m_indices = [];

        public void Clear() => m_indices.Clear();

        public bool TryGetIndex(T position, out int visitIndex) => m_indices.TryGetValue(position, out visitIndex);

        public void SetIndex(T position, int visitIndex) => m_indices[position] = visitIndex;
    }

    readonly IAStarWorld<T> m_world;
    readonly IAStarStorage<T> m_storage;
    readonly List<Visit> m_visits = [];
    readonly PriorityQueue<int, (float EstimatedCost, int DiscoveryOrder)> m_frontier = new();
    readonly DynamicArray<T> m_neighbors = [];

    public AStar(IAStarWorld<T> world, IAStarStorage<T> storage = null) {
        m_world = world ?? throw new ArgumentNullException(nameof(world));
        m_storage = storage ?? new DictionaryStorage();
    }

    public float PathCost { get; private set; }

    public int PositionsChecked { get; private set; }

    // 路径从终点倒排，省略起点。用尽展开额度时，返回已展开位置中估计距离最近的路径。
    public void FindPath(T start, T goal, int maxPositionsToCheck, DynamicArray<T> path) {
        ArgumentNullException.ThrowIfNull(path);
        path.Clear();
        PathCost = 0f;
        PositionsChecked = 0;
        m_frontier.Clear();
        m_visits.Clear();
        m_storage.Clear();

        EnqueueVisit(new Visit(start, -1, 0f, 0f, 0));
        int bestPartial = -1;
        while (PositionsChecked < maxPositionsToCheck && m_frontier.TryDequeue(out int visitIndex, out _)) {
            Visit visit = m_visits[visitIndex];
            // 路径改善时追加新条目，取出旧条目时跳过，且不计入展开额度。
            if (!m_storage.TryGetIndex(visit.Position, out int currentIndex) || currentIndex != visitIndex) {
                continue;
            }

            if (m_world.IsGoal(visit.Position)) {
                BuildPath(visitIndex, path);
                return;
            }

            PositionsChecked++;
            if (visit.PreviousIndex >= 0 && IsBetterPartial(visit, bestPartial)) {
                bestPartial = visitIndex;
            }

            Expand(visit, visitIndex, goal);
        }

        if (bestPartial >= 0) {
            BuildPath(bestPartial, path);
        }
    }

    void Expand(Visit visit, int visitIndex, T goal) {
        m_neighbors.Clear();
        m_world.Neighbors(visit.Position, m_neighbors);
        for (int i = 0; i < m_neighbors.Count; i++) {
            T neighbor = m_neighbors.Array[i];
            float edgeCost = m_world.Cost(visit.Position, neighbor);
            float cost = visit.Cost + edgeCost;
            if (edgeCost < 0f || !float.IsFinite(cost)) {
                continue;
            }

            if (m_storage.TryGetIndex(neighbor, out int previousIndex)) {
                Visit previous = m_visits[previousIndex];
                if (cost < previous.Cost) {
                    EnqueueVisit(previous with { PreviousIndex = visitIndex, Cost = cost });
                }
            }
            else {
                float heuristic = m_world.Heuristic(neighbor, goal);
                EnqueueVisit(new Visit(neighbor, visitIndex, cost, heuristic, m_visits.Count));
            }
        }
    }

    void EnqueueVisit(Visit visit) {
        int index = m_visits.Count;
        m_visits.Add(visit);
        m_storage.SetIndex(visit.Position, index);
        m_frontier.Enqueue(index, (visit.Cost + visit.Heuristic, visit.DiscoveryOrder));
    }

    bool IsBetterPartial(Visit visit, int bestIndex) {
        if (bestIndex < 0) {
            return true;
        }

        Visit best = m_visits[bestIndex];
        return visit.Heuristic < best.Heuristic || (visit.Heuristic == best.Heuristic && visit.Cost < best.Cost);
    }

    void BuildPath(int visitIndex, DynamicArray<T> path) {
        Visit visit = m_visits[visitIndex];
        PathCost = visit.Cost;
        // 前驱引用创建时的访问编号，已展开位置重新入队时也不会改写原路径。
        while (visit.PreviousIndex >= 0) {
            path.Add(visit.Position);
            visit = m_visits[visit.PreviousIndex];
        }
    }
}
