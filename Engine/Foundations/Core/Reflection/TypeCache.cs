using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Engine.Serialization;

public static class TypeCache {
    internal sealed record AssemblySnapshot(long Generation, Assembly[] All, Assembly[] User);
    sealed record AssemblyClassification(bool IsSystem);

    static readonly Lock m_snapshotLock = new();
    static readonly ConcurrentDictionary<(string Name, bool SkipSystemAssemblies), Type> m_types = new();
    static readonly ConditionalWeakTable<Assembly, AssemblyClassification> m_assemblyClassifications = new();
    static readonly Dictionary<string, string> m_shortToLong = new(StringComparer.Ordinal);
    static readonly Dictionary<string, string> m_longToShort = new(StringComparer.Ordinal);
    static readonly Dictionary<string, Type> m_knownTypes = new(StringComparer.Ordinal);
    static long m_assemblyGeneration;
    static AssemblySnapshot m_snapshot;

    public static ReadOnlyList<Assembly> LoadedAssemblies => new(GetAssemblySnapshot().All);

    static TypeCache() {
        AddShortTypeName("bool", typeof(bool));
        AddShortTypeName("sbyte", typeof(sbyte));
        AddShortTypeName("byte", typeof(byte));
        AddShortTypeName("short", typeof(short));
        AddShortTypeName("ushort", typeof(ushort));
        AddShortTypeName("int", typeof(int));
        AddShortTypeName("uint", typeof(uint));
        AddShortTypeName("long", typeof(long));
        AddShortTypeName("ulong", typeof(ulong));
        AddShortTypeName("float", typeof(float));
        AddShortTypeName("double", typeof(double));
        AddShortTypeName("char", typeof(char));
        AddShortTypeName("string", typeof(string));
        AddShortTypeName("Vector2", typeof(Vector2));
        AddShortTypeName("Vector3", typeof(Vector3));
        AddShortTypeName("Vector4", typeof(Vector4));
        AddShortTypeName("Quaternion", typeof(Quaternion));
        AddShortTypeName("Matrix", typeof(Matrix));
        AddShortTypeName("Color", typeof(Color));
        AddShortTypeName("Point2", typeof(Point2));
        AddShortTypeName("Point3", typeof(Point3));
        AddShortTypeName("Rectangle", typeof(Rectangle));
        AddShortTypeName("Box", typeof(Box));
        AddShortTypeName("BoundingRectangle", typeof(BoundingRectangle));
        AddShortTypeName("BoundingBox", typeof(BoundingBox));
        AddShortTypeName("BoundingCircle", typeof(BoundingCircle));
        AddShortTypeName("BoundingSphere", typeof(BoundingSphere));
        AddShortTypeName("Plane", typeof(Plane));
        AddShortTypeName("Ray2", typeof(Ray2));
        AddShortTypeName("Ray3", typeof(Ray3));
        // 加载器回调只推进代数，反射解析可能再次触发加载事件。
        AppDomain.CurrentDomain.AssemblyLoad += static (_, _) => Interlocked.Increment(ref m_assemblyGeneration);
    }

    internal static AssemblySnapshot GetAssemblySnapshot() {
        AssemblySnapshot snapshot = Volatile.Read(ref m_snapshot);
        if (snapshot?.Generation == Volatile.Read(ref m_assemblyGeneration)) {
            return snapshot;
        }

        lock (m_snapshotLock) {
            long generation = Volatile.Read(ref m_assemblyGeneration);
            if (m_snapshot?.Generation != generation) {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                Assembly[] user = Array.FindAll(all, static assembly => !IsKnownSystemAssembly(assembly));
                Volatile.Write(ref m_snapshot, new AssemblySnapshot(generation, all, user));
            }
            return m_snapshot;
        }
    }

    public static bool IsKnownSystemAssembly(Assembly assembly) {
        ArgumentNullException.ThrowIfNull(assembly);
        return m_assemblyClassifications.GetValue(assembly, static item => new(ClassifySystemAssembly(item))).IsSystem;
    }

    static bool ClassifySystemAssembly(Assembly assembly) {
        AssemblyName name = assembly.GetName();
        string simpleName = name.Name ?? string.Empty;
        if (IsAssemblyFamily(simpleName, "Silk.NET")
            || IsAssemblyFamily(simpleName, "OpenTK")
            || IsAssemblyFamily(simpleName, "SharpDX")) {
            return true;
        }
        byte[] token = name.GetPublicKeyToken();
        return token is { Length: > 0 } && Convert.ToHexString(token) is
            "B77A5C561934E089" or "31BF3856AD364E35" or "B03F5F7F11D50A3A" or "89845DCD8080CC91"
            or "7CEC85D7BEA7798E" or "CC7B13FFCD2DDD51" or "ADB9793829DDAE60";
    }

    static bool IsAssemblyFamily(string name, string family) =>
        name.Equals(family, StringComparison.OrdinalIgnoreCase)
        || (name.Length > family.Length && name[family.Length] == '.'
            && name.StartsWith(family, StringComparison.OrdinalIgnoreCase));

    public static Type FindType(string typeName, bool skipSystemAssemblies, bool throwIfNotFound) {
        string longTypeName = GetLongTypeName(typeName);
        // 设置文件中的内置别名是显式类型映射，不需要搜索系统程序集。
        if (m_knownTypes.TryGetValue(longTypeName, out Type knownType)) {
            return knownType;
        }
        var cacheKey = (longTypeName, skipSystemAssemblies);
        if (m_types.TryGetValue(cacheKey, out Type cached)) {
            return cached;
        }

        AssemblySnapshot snapshot = GetAssemblySnapshot();
        Type type = SelectType(snapshot, longTypeName, skipSystemAssemblies);
        if (type == null && snapshot.Generation != Volatile.Read(ref m_assemblyGeneration)) {
            type = SelectType(GetAssemblySnapshot(), longTypeName, skipSystemAssemblies);
        }
        if (type != null) {
            return m_types.GetOrAdd(cacheKey, type);
        }
        // 未命中的名称仍可由后加载的模组提供。
        return throwIfNotFound
            ? throw new InvalidOperationException($"Type \"{longTypeName}\" not found in any loaded assembly.")
            : null;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Browser 发布配置保留按名称解析的引擎及游戏程序集。")]
    static Type SelectType(AssemblySnapshot snapshot, string typeName, bool skipSystemAssemblies) {
        foreach (Assembly assembly in skipSystemAssemblies ? snapshot.User : snapshot.All) {
            try {
                Type type = assembly.GetType(typeName);
                if (type != null) {
                    return type;
                }
            }
            catch (Exception exception) when (exception is TypeLoadException or FileNotFoundException
                or FileLoadException or BadImageFormatException or NotSupportedException) {
                // 当前程序集缺少依赖时，仍检查后面的程序集。
            }
        }
        return null;
    }

    public static string GetShortTypeName(string longTypeName) =>
        m_longToShort.TryGetValue(longTypeName, out string value) ? value : longTypeName;

    public static string GetLongTypeName(string shortTypeName) =>
        m_shortToLong.TryGetValue(shortTypeName, out string value) ? value : shortTypeName;

    static void AddShortTypeName(string shortTypeName, Type type) {
        string longTypeName = type.FullName;
        m_shortToLong.Add(shortTypeName, longTypeName);
        m_longToShort.Add(longTypeName, shortTypeName);
        m_knownTypes.Add(longTypeName, type);
    }
}
