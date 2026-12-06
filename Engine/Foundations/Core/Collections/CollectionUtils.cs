namespace Engine;

public static class CollectionUtils {
    public static void RandomShuffle<T>(this IList<T> list, Func<int, int> nextIndex) {
        for (int last = list.Count - 1; last > 0; last--) {
            int index = nextIndex(last + 1);
            T selected = list[index];
            list[index] = list[last];
            list[last] = selected;
        }
    }
}
