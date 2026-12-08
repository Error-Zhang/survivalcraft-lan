using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Graphics;
using Engine.Media;
// ReSharper disable MethodOverloadWithOptionalParameter

namespace Game {
    public static class ContentManager {
        internal static ConcurrentDictionary<string, ContentInfo> Resources = [];
        internal static Dictionary<string, IContentReader.IContentReader> ReaderList = [];
        readonly record struct CacheKey(Type Type, string Path, bool IsDefault);

        sealed class PendingDecode(CacheKey request, CacheKey canonical) {
            public readonly CacheKey Request = request;
            public readonly CacheKey Canonical = canonical;
            public bool Invalidated;
        }

        static readonly Lock s_cacheLock = new();
        static readonly Dictionary<CacheKey, object> s_cache = [];
        static readonly Dictionary<object, int> s_cacheReferences = new(ReferenceEqualityComparer.Instance);
        static readonly HashSet<PendingDecode> s_pendingDecodes = [];
        static readonly ConditionalWeakTable<IDisposable, object> s_retiredValues = new();
        static readonly object s_retiredMarker = new();
        static readonly ManualResetEventSlim s_resourcesReady = new(true);
        static int s_replacementThreadId;

        public static void Initialize() {
            WaitForResourceRegistry();
            List<IDisposable> retired;
            lock (s_cacheLock) {
                ReaderList.Clear();
                foreach (ContentInfo content in Resources.Values) {
                    content.Dispose();
                }
                Resources.Clear();
                retired = DetachCachedValues(static _ => true, includeAliases: false);
            }
            DisposeValues(retired);
            Display.DeviceReset -= Display_DeviceReset;
            Display.DeviceReset += Display_DeviceReset;
            Storage.LoadContentStreamCallback = GetStream;
            ModelFormatRegistry.ExternalStreamResolver = GetStream;
        }

        public static T Get<T>(string name) where T : class => Get(typeof(T), name, null, true) as T;

        public static T Get<T>(string name, string suffix = null) where T : class => Get(typeof(T), name, suffix, true) as T;

        public static T Get<T>(string name, string suffix = null, bool throwOnNotFound = true) where T : class =>
            Get(typeof(T), name, suffix, throwOnNotFound) as T;

        public static object Get(Type type, string name) => Get(type, name, null, true);

        public static object Get(Type type, string name, string suffix = null) => Get(type, name, suffix, true);

        public static object Get(Type type, string name, string suffix = null, bool throwOnNotFound = true) {
            ArgumentNullException.ThrowIfNull(type);
            ArgumentNullException.ThrowIfNull(name);
            WaitForResourceRegistry();
            if (type == typeof(Subtexture)) {
                return TextureAtlasManager.GetSubtexture(name, throwOnNotFound);
            }
            CacheKey request = new(type, suffix == null ? name : WithSuffix(name, suffix), suffix == null);
            if (type == typeof(Stream)) {
                return GetStream(request.Path) ?? MissingResource(request, throwOnNotFound);
            }

            while (true) {
                PendingDecode pending;
                ContentInfo[] contents;
                IContentReader.IContentReader reader;
                lock (s_cacheLock) {
                    if (s_cache.TryGetValue(request, out object cached)) {
                        return cached;
                    }
                    if (!ReaderList.TryGetValue(type.FullName ?? type.Name, out reader)) {
                        return null;
                    }
                    contents = FindInputs(request, name, reader.DefaultSuffix);
                    if (contents.Length == 0) {
                        return MissingResource(request, throwOnNotFound);
                    }
                    // 只有唯一输入时，默认请求和显式后缀才复用解码结果。
                    CacheKey canonical = contents.Length == 1 ? new(type, contents[0].AbsolutePath, false) : request;
                    if (s_cache.TryGetValue(canonical, out cached)) {
                        AddCachedValue(request, cached);
                        return cached;
                    }
                    pending = new(request, canonical);
                    s_pendingDecodes.Add(pending);
                }

                // 读取器可以嵌套读取其他资源，解码不能占用缓存锁。
                object decoded;
                try {
                    decoded = reader.Get(contents);
                }
                catch {
                    lock (s_cacheLock) {
                        s_pendingDecodes.Remove(pending);
                    }
                    throw;
                }

                object result = null;
                bool retry;
                IDisposable retired;
                lock (s_cacheLock) {
                    s_pendingDecodes.Remove(pending);
                    retry = pending.Invalidated;
                    if (!retry && !s_cache.TryGetValue(pending.Canonical, out result)
                        && type.IsInstanceOfType(decoded)
                        && (decoded is not IDisposable disposable || !s_retiredValues.TryGetValue(disposable, out _))) {
                        result = decoded;
                        AddCachedValue(pending.Canonical, result);
                    }
                    if (result != null) {
                        AddCachedValue(request, result);
                    }
                    retired = RetireValue(decoded);
                }
                retired?.Dispose();
                if (!retry) {
                    return result;
                }
            }
        }

        static string WithSuffix(string name, string suffix) => suffix.StartsWith('.') ? name + suffix : $"{name}.{suffix}";

        static object MissingResource(CacheKey request, bool throwOnNotFound) =>
            throwOnNotFound ? throw new Exception($"Not Found Res [{request.Path}][{request.Type.FullName}]") : null;

        static ContentInfo[] FindInputs(CacheKey request, string name, string[] defaultSuffixes) {
            if (!request.IsDefault) {
                return Resources.TryGetValue(request.Path, out ContentInfo content) ? [content] : [];
            }
            List<ContentInfo> contents = [];
            foreach (string suffix in defaultSuffixes) {
                if (Resources.TryGetValue(WithSuffix(name, suffix), out ContentInfo content)) {
                    contents.Add(content);
                }
            }
            return contents.ToArray();
        }

        static void AddCachedValue(CacheKey key, object value) {
            if (s_cache.TryAdd(key, value)) {
                s_cacheReferences[value] = s_cacheReferences.GetValueOrDefault(value) + 1;
            }
        }

        public static Stream GetStream(string path) {
            WaitForResourceRegistry();
            return Resources.TryGetValue(path, out ContentInfo contentInfo) ? contentInfo.OpenRead() : null;
        }

        internal static void ReplaceResources(Action populate) {
            ArgumentNullException.ThrowIfNull(populate);
            WaitForResourceRegistry();
            List<ContentInfo> previous;
            List<IDisposable> retired;
            int threadId = Environment.CurrentManagedThreadId;
            s_resourcesReady.Reset();
            Volatile.Write(ref s_replacementThreadId, threadId);
            try {
                lock (s_cacheLock) {
                    previous = Resources.Values.ToList();
                    Resources.Clear();
                    retired = DetachCachedValues(static _ => true, includeAliases: false);
                }
                DisposeValues(retired);
                foreach (ContentInfo content in previous) {
                    content.Dispose();
                }
                populate();
            }
            finally {
                Volatile.Write(ref s_replacementThreadId, 0);
                s_resourcesReady.Set();
            }
        }

        public static void Add(ContentInfo contentInfo) {
            ArgumentNullException.ThrowIfNull(contentInfo);
            WaitForResourceRegistry();
            ContentInfo replaced;
            List<IDisposable> retired;
            lock (s_cacheLock) {
                Resources.TryGetValue(contentInfo.AbsolutePath, out replaced);
                Resources[contentInfo.AbsolutePath] = contentInfo;
                retired = s_cache.Count > 0 || s_pendingDecodes.Count > 0
                    ? DetachCachedValues(key => key.Path == contentInfo.AbsolutePath
                        || key.IsDefault && key.Path == contentInfo.ContentPath, includeAliases: false)
                    : null;
            }
            DisposeValues(retired);
            if (replaced != null && !ReferenceEquals(replaced, contentInfo)) {
                replaced.Dispose();
            }
        }

        static void WaitForResourceRegistry() {
            if (Volatile.Read(ref s_replacementThreadId) != Environment.CurrentManagedThreadId) {
                s_resourcesReady.Wait();
            }
        }

        /// <summary>
        ///     使指定资源路径及其后缀对应的已解码缓存失效。
        /// </summary>
        public static void InvalidateResourceCache(string assetPath) {
            if (string.IsNullOrWhiteSpace(assetPath)) {
                return;
            }
            string normalizedPath = assetPath.Replace((char)92, '/');
            string pathWithoutExtension = normalizedPath;
            int extensionIndex = normalizedPath.LastIndexOf('.');
            int separatorIndex = normalizedPath.LastIndexOf('/');
            if (extensionIndex > separatorIndex) {
                pathWithoutExtension = normalizedPath.Substring(0, extensionIndex);
            }
            string pathPrefix = pathWithoutExtension + ".";
            List<IDisposable> retired;
            lock (s_cacheLock) {
                retired = DetachCachedValues(key => key.Path == normalizedPath || key.Path == pathWithoutExtension
                    || key.Path.StartsWith(pathPrefix, StringComparison.Ordinal), includeAliases: true);
            }
            DisposeValues(retired);
        }

        /// <summary>
        ///     可能需要带上文件后缀，即获取名字+获取的后缀
        /// </summary>
        /// <param name="name"></param>
        public static void Dispose(string name) {
            List<IDisposable> retired;
            lock (s_cacheLock) {
                retired = DetachCachedValues(key => key.Path == name, includeAliases: true);
            }
            DisposeValues(retired);
        }

        /// <param name="key">全路径，需要带后缀</param>
        public static bool ContainsKey(string key) {
            WaitForResourceRegistry();
            return Resources.ContainsKey(key);
        }

        public static bool IsContent(object content) {
            lock (s_cacheLock) {
                return content != null && s_cacheReferences.ContainsKey(content);
            }
        }

        static List<IDisposable> DetachCachedValues(Predicate<CacheKey> matches, bool includeAliases) {
            foreach (PendingDecode pending in s_pendingDecodes) {
                pending.Invalidated |= matches(pending.Request) || matches(pending.Canonical);
            }
            List<CacheKey> keys = null;
            HashSet<object> aliasedValues = null;
            foreach ((CacheKey key, object value) in s_cache) {
                if (!matches(key)) {
                    continue;
                }
                (keys ??= []).Add(key);
                if (includeAliases && s_cacheReferences[value] > 1) {
                    (aliasedValues ??= new(ReferenceEqualityComparer.Instance)).Add(value);
                }
            }
            if (aliasedValues != null) {
                foreach ((CacheKey key, object value) in s_cache) {
                    if (aliasedValues.Contains(value) && !matches(key)) {
                        keys.Add(key);
                    }
                }
            }

            List<IDisposable> retired = null;
            if (keys != null) {
                foreach (CacheKey key in keys) {
                    s_cache.Remove(key, out object value);
                    int references = s_cacheReferences[value] - 1;
                    if (references > 0) {
                        s_cacheReferences[value] = references;
                    }
                    else {
                        s_cacheReferences.Remove(value);
                        if (RetireValue(value) is IDisposable released) {
                            (retired ??= []).Add(released);
                        }
                    }
                }
            }
            return retired;
        }

        static IDisposable RetireValue(object value) {
            if (value is not IDisposable disposable || s_cacheReferences.ContainsKey(value)
                || s_retiredValues.TryGetValue(disposable, out _)) {
                return null;
            }
            s_retiredValues.Add(disposable, s_retiredMarker);
            return disposable;
        }

        static void DisposeValues(List<IDisposable> retired) {
            if (retired == null) {
                return;
            }
            foreach (IDisposable value in retired) {
                value.Dispose();
            }
        }

        public static void Display_DeviceReset() {
            // 保留缓存中的对象引用，由图形资源各自的设备重建逻辑处理。
            lock (s_cacheLock) {
                foreach (PendingDecode pending in s_pendingDecodes) {
                    Type type = pending.Request.Type;
                    pending.Invalidated |= typeof(Texture2D).IsAssignableFrom(type)
                        || typeof(Model).IsAssignableFrom(type) || typeof(BitmapFont).IsAssignableFrom(type);
                }
            }
        }

        public static ReadOnlyList<ContentInfo> List() {
            WaitForResourceRegistry();
            return new(Resources.Values.ToDynamicArray());
        }

        public static ReadOnlyList<ContentInfo> List(string directory) {
            WaitForResourceRegistry();
            List<ContentInfo> contents = [];
            if (!directory.EndsWith('/')) {
                directory += "/";
            }
            foreach (ContentInfo content in Resources.Values) {
                if (content.ContentPath.StartsWith(directory)) {
                    contents.Add(content);
                }
            }
            return new ReadOnlyList<ContentInfo>(contents);
        }

        public static void AddContentReader(IContentReader.IContentReader reader) {
            WaitForResourceRegistry();
            lock (s_cacheLock) {
                ReaderList.TryAdd(reader.Type, reader);
            }
        }
    }
}
