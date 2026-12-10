using Engine.Graphics;

namespace Engine.Animation {
    /// <summary>
    /// 动画来源对象池 - 复用 IAnimationSource 实例避免 GC 压力
    /// </summary>
    public static class AnimationSourcePool {
        static readonly Stack<ClipAnimationSource> s_clipPool = new();
        static readonly Lock s_lock = new();
        static int s_maxPoolSize = 64;

        /// <summary>
        /// 设置池最大大小
        /// </summary>
        public static void SetMaxPoolSize(int size) {
            lock (s_lock) {
                s_maxPoolSize = Math.Max(0, size);
                while (s_clipPool.Count > s_maxPoolSize) {
                    s_clipPool.Pop();
                }
            }
        }

        /// <summary>
        /// 租用关键帧动画源
        /// </summary>
        public static ClipAnimationSource RentClip(Model model, ModelAnimation animation, AnimationSourceConfig config = null) {
            lock (s_lock) {
                if (s_clipPool.Count > 0) {
                    ClipAnimationSource source = s_clipPool.Pop();
                    source.Reinitialize(model, animation, config);
                    return source;
                }
            }
            return new ClipAnimationSource(model, animation, config);
        }

        /// <summary>
        /// 归还动画源到池
        /// </summary>
        public static void Return(IAnimationSource source) {
            if (source == null) {
                return;
            }
            lock (s_lock) {
                if (s_clipPool.Count >= s_maxPoolSize) {
                    return;
                }
                if (source is ClipAnimationSource clipSource) {
                    clipSource.ReleaseForPool();
                    s_clipPool.Push(clipSource);
                }
                // DriverAnimationSource 通常绑定到层，不需要池化
            }
        }

        /// <summary>
        /// 清空对象池
        /// </summary>
        public static void Clear() {
            lock (s_lock) {
                s_clipPool.Clear();
            }
        }

        /// <summary>
        /// 获取当前池中对象数量
        /// </summary>
        public static int Count {
            get {
                lock (s_lock) {
                    return s_clipPool.Count;
                }
            }
        }
    }

    /// <summary>
    /// 外部动画缓存 - 共享动画数据避免重复加载
    /// </summary>
    public static class AnimationCache {
        static readonly Dictionary<string, WeakReference<LoadedAnimationData>> s_cache = new(StringComparer.Ordinal);
        static readonly Lock s_lock = new();

        /// <summary>
        /// 获取或加载动画
        /// </summary>
        public static LoadedAnimationData GetOrLoad(string path, string animationName, Func<string, LoadedAnimationData> loader) {
            string cacheKey = string.IsNullOrEmpty(animationName) ? path : $"{path}#{animationName}";
            lock (s_lock) {
                if (s_cache.TryGetValue(cacheKey, out WeakReference<LoadedAnimationData> weakRef)
                    && weakRef.TryGetTarget(out LoadedAnimationData cached)) {
                    return cached;
                }
            }

            // 加载过程可能读取文件或解析资源，不能占用缓存锁阻塞其他动画请求。
            LoadedAnimationData loaded = loader(path);
            if (loaded == null) {
                return null;
            }

            lock (s_lock) {
                if (s_cache.TryGetValue(cacheKey, out WeakReference<LoadedAnimationData> weakRef)
                    && weakRef.TryGetTarget(out LoadedAnimationData cached)) {
                    return cached;
                }
                s_cache[cacheKey] = new WeakReference<LoadedAnimationData>(loaded);
                return loaded;
            }
        }

        /// <summary>
        /// 尝试从缓存获取
        /// </summary>
        public static bool TryGet(string path, string animationName, out LoadedAnimationData data) {
            string cacheKey = string.IsNullOrEmpty(animationName) ? path : $"{path}#{animationName}";
            data = null;
            lock (s_lock) {
                if (s_cache.TryGetValue(cacheKey, out WeakReference<LoadedAnimationData> weakRef)) {
                    return weakRef.TryGetTarget(out data);
                }
            }
            return false;
        }

        /// <summary>
        /// 添加到缓存
        /// </summary>
        public static void Add(string path, string animationName, LoadedAnimationData data) {
            if (data == null) {
                return;
            }
            string cacheKey = string.IsNullOrEmpty(animationName) ? path : $"{path}#{animationName}";
            lock (s_lock) {
                s_cache[cacheKey] = new WeakReference<LoadedAnimationData>(data);
            }
        }

        /// <summary>
        /// 清空缓存
        /// </summary>
        public static void Clear() {
            lock (s_lock) {
                s_cache.Clear();
            }
        }

        /// <summary>
        /// 清理已被 GC 回收的缓存项
        /// </summary>
        public static void Compact() {
            lock (s_lock) {
                List<string> deadKeys = s_cache.Where(kvp => !kvp.Value.TryGetTarget(out _)).Select(kvp => kvp.Key).ToList();
                foreach (string key in deadKeys) {
                    s_cache.Remove(key);
                }
            }
        }

        /// <summary>
        /// 获取缓存项数量
        /// </summary>
        public static int Count {
            get {
                lock (s_lock) {
                    return s_cache.Count;
                }
            }
        }
    }

    /// <summary>
    /// 已加载的动画数据
    /// </summary>
    public class LoadedAnimationData {
        public string Path { get; }
        public object Data { get; }
        public List<ModelAnimation> Animations { get; }

        public LoadedAnimationData(string path, object data, List<ModelAnimation> animations = null) {
            Path = path;
            Data = data;
            Animations = animations ?? new List<ModelAnimation>();
        }

        /// <summary>
        /// 获取指定名称的动画
        /// </summary>
        public ModelAnimation GetAnimation(string name) {
            return Animations?.FirstOrDefault(a => a.Name == name);
        }
    }
}
