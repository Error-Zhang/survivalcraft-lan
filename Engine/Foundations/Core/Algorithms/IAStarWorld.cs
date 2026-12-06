namespace Engine.Algorithms;

public interface IAStarWorld<T> {
    // 可通行边的成本为有限非负数，正无穷表示不可通行。
    float Cost(T from, T to);

    void Neighbors(T position, DynamicArray<T> neighbors);

    // 若要求最短路径，估计值不得超过到目标的最小剩余成本。
    float Heuristic(T position, T goal);

    bool IsGoal(T position);
}
