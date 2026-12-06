namespace Engine.Algorithms;

public interface IAStarStorage<T> {
    void Clear();

    // 每个位置记录当前代价最低的访问编号。
    bool TryGetIndex(T position, out int visitIndex);

    void SetIndex(T position, int visitIndex);
}
