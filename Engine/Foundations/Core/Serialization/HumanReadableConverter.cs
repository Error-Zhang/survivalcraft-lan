using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Engine.Serialization;

public static class HumanReadableConverter {
    sealed record ConverterSnapshot(
        long Generation,
        Dictionary<Type, Lazy<IHumanReadableConverter>> Converters,
        HashSet<Assembly> ScannedAssemblies
    );

    readonly record struct ScanResult(
        Assembly Assembly,
        Dictionary<Type, Lazy<IHumanReadableConverter>> Converters,
        bool Complete
    );

    static readonly Lock m_registrationLock = new();
    static ConverterSnapshot m_snapshot = new(-1, [], []);

    public static string ConvertToString(object value) {
        if (value == null) {
            return string.Empty;
        }
        Type type = value.GetType();
        try {
            return GetConverter(type, true).ConvertToString(value);
        }
        catch (Exception exception) {
            throw new InvalidOperationException($"Cannot convert value of type \"{type.FullName}\" to string.", exception);
        }
    }

    public static bool TryConvertFromString(Type type, string data, out object result) {
        try {
            ArgumentNullException.ThrowIfNull(type);
            result = ConvertValueFromString(type, data);
            return true;
        }
        catch (Exception) {
            result = null;
            return false;
        }
    }

    public static bool TryConvertFromString<T>(string data, out T result) {
        if (TryConvertFromString(typeof(T), data, out object value)) {
            result = (T)value;
            return true;
        }
        result = default;
        return false;
    }

    public static object ConvertFromString(Type type, string data) {
        ArgumentNullException.ThrowIfNull(type);
        try {
            return ConvertValueFromString(type, data);
        }
        catch (Exception exception) {
            throw new InvalidOperationException($"Cannot convert string \"{data}\" to value of type \"{type.FullName}\".", exception);
        }
    }

    static object ConvertValueFromString(Type type, string data) {
        Type underlyingType = Nullable.GetUnderlyingType(type);
        if (underlyingType != null && string.IsNullOrEmpty(data)) {
            return null;
        }
        Type convertedType = underlyingType ?? type;
        object value = GetConverter(convertedType, true).ConvertFromString(convertedType, data);
        if (value != null ? !convertedType.IsInstanceOfType(value) : convertedType.IsValueType) {
            throw new InvalidOperationException($"Converter returned an incompatible value for type \"{type.FullName}\".");
        }
        return value;
    }

    public static T ConvertFromString<T>(string data) => (T)ConvertFromString(typeof(T), data);

    public static bool IsTypeSupported(Type type) {
        ArgumentNullException.ThrowIfNull(type);
        return GetConverter(Nullable.GetUnderlyingType(type) ?? type, false) != null;
    }

    public static string ValuesListToString<T>(char separator, params T[] values) {
        ArgumentNullException.ThrowIfNull(values);
        string[] converted = new string[values.Length];
        for (int i = 0; i < values.Length; i++) {
            converted[i] = ConvertToString(values[i]);
        }
        return string.Join(separator, converted);
    }

    public static T[] ValuesListFromString<T>(char separator, string data) {
        if (string.IsNullOrEmpty(data)) {
            return [];
        }
        string[] parts = data.Split(separator, StringSplitOptions.None);
        T[] values = new T[parts.Length];
        for (int i = 0; i < parts.Length; i++) {
            values[i] = ConvertFromString<T>(parts[i]);
        }
        return values;
    }

    static IHumanReadableConverter GetConverter(Type type, bool throwIfNotFound) {
        Dictionary<Type, Lazy<IHumanReadableConverter>> converters = GetConverterSnapshot().Converters;
        // 优先精确类型，再取最近的基类。避免缓存回退结果而遮住后加载的模组注册。
        for (Type candidate = type; candidate != null; candidate = candidate.BaseType) {
            if (converters.TryGetValue(candidate, out Lazy<IHumanReadableConverter> converter)) {
                try {
                    return converter.Value;
                }
                catch (Exception) when (!throwIfNotFound) {
                    return null;
                }
            }
        }

        return throwIfNotFound
            ? throw new InvalidOperationException($"IHumanReadableConverter for type \"{type.FullName}\" not found in any loaded assembly.")
            : null;
    }

    static ConverterSnapshot GetConverterSnapshot() {
        TypeCache.AssemblySnapshot assemblies = TypeCache.GetAssemblySnapshot();
        ConverterSnapshot published = Volatile.Read(ref m_snapshot);
        if (published.Generation >= assemblies.Generation) {
            return published;
        }

        // 读取类型和特性可能加载依赖，因此在注册锁外扫描。
        List<ScanResult> discovered = [];
        foreach (Assembly assembly in assemblies.User) {
            if (!published.ScannedAssemblies.Contains(assembly)) {
                discovered.Add(ScanAssembly(assembly));
            }
        }

        lock (m_registrationLock) {
            published = m_snapshot;
            if (published.Generation >= assemblies.Generation) {
                return published;
            }
            Dictionary<Type, Lazy<IHumanReadableConverter>> converters = new(published.Converters);
            HashSet<Assembly> scannedAssemblies = new(published.ScannedAssemblies);
            foreach (ScanResult result in discovered) {
                if (scannedAssemblies.Contains(result.Assembly)) {
                    continue;
                }
                // 重复声明保留已注册的实现，也复用已创建的实例。
                foreach ((Type type, Lazy<IHumanReadableConverter> converter) in result.Converters) {
                    converters.TryAdd(type, converter);
                }
                if (result.Complete) {
                    scannedAssemblies.Add(result.Assembly);
                }
            }
            ConverterSnapshot updated = new(assemblies.Generation, converters, scannedAssemblies);
            Volatile.Write(ref m_snapshot, updated);
            return updated;
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Browser 发布配置保留通过特性扫描的转换器程序集。")]
    [UnconditionalSuppressMessage("Trimming", "IL2065", Justification = "Browser 发布配置保留这些程序集的转换器构造函数。")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Browser 发布配置保留这些程序集的转换器构造函数。")]
    static ScanResult ScanAssembly(Assembly assembly) {
        Type[] types;
        bool complete = true;
        try {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception) {
            // 先注册可加载的类型，其余留待依赖程序集加载后再次扫描。
            types = exception.Types;
            complete = false;
        }
        catch (Exception exception) when (IsMissingDependency(exception)) {
            return new ScanResult(assembly, [], false);
        }

        Dictionary<Type, Lazy<IHumanReadableConverter>> converters = [];
        foreach (Type type in types) {
            if (type == null || type.IsAbstract || type.ContainsGenericParameters || !typeof(IHumanReadableConverter).IsAssignableFrom(type)) {
                continue;
            }
            try {
                HumanReadableConverterAttribute attribute = type.GetCustomAttribute<HumanReadableConverterAttribute>(inherit: false);
                if (attribute == null) {
                    continue;
                }
                ConstructorInfo constructor = type.GetConstructor(Type.EmptyTypes);
                if (constructor == null) {
                    continue;
                }
                Lazy<IHumanReadableConverter> converter = new(() => (IHumanReadableConverter)constructor.Invoke(null));
                foreach (Type target in attribute.Types) {
                    if (target != null) {
                        converters.TryAdd(target, converter);
                    }
                }
            }
            catch (Exception exception) when (IsMissingDependency(exception)) {
                complete = false;
            }
            catch (CustomAttributeFormatException) {
                // 无效的转换器特性不影响同一程序集的其余类型。
            }
        }
        return new ScanResult(assembly, converters, complete);
    }

    static bool IsMissingDependency(Exception exception) => exception is TypeLoadException or FileNotFoundException
        or FileLoadException or BadImageFormatException or NotSupportedException;
}
