using System.Reflection;
using System.Reflection.Emit;
using Engine.Serialization;
using Xunit;

namespace Survivalcraft.UnitTests;

[CollectionDefinition("Reflection discovery", DisableParallelization = true)]
public sealed class ReflectionDiscoveryCollection { }

[Collection("Reflection discovery")]
public sealed class ReflectionDiscoveryTest {
    [Fact]
    public void SystemFilterHasItsOwnCacheAndExplicitAliasesStillResolve() {
        AssemblyBuilder assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Silk.NET.DiscoveryTest"), AssemblyBuilderAccess.Run);
        Type type = assembly.DefineDynamicModule("Test").DefineType("Test.SystemFilter", TypeAttributes.Public).CreateType();

        Assert.Same(type, TypeCache.FindType(type.FullName, skipSystemAssemblies: false, throwIfNotFound: true));
        Assert.Null(TypeCache.FindType(type.FullName, skipSystemAssemblies: true, throwIfNotFound: false));
        Assert.Same(typeof(int), TypeCache.FindType("int", skipSystemAssemblies: true, throwIfNotFound: true));
    }

    [Fact]
    public void ATypeMissDoesNotPreventAResolutionAfterAssemblyLoad() {
        const string name = "Test.Discovery.LateLoaded";
        var previous = TypeCache.LoadedAssemblies;
        Assert.Null(TypeCache.FindType(name, true, false));

        AssemblyBuilder assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Test.LateLoaded"), AssemblyBuilderAccess.Run);
        Type type = assembly.DefineDynamicModule("Test").DefineType(name, TypeAttributes.Public).CreateType();

        Assert.Same(type, TypeCache.FindType(name, true, true));
        Assert.DoesNotContain(type.Assembly, previous);
        Assert.Contains(type.Assembly, TypeCache.LoadedAssemblies);
    }

    [Fact]
    public void LateExactConvertersReplaceMissesAndBaseFallbacks() {
        LateDerived value = new();
        Assert.False(HumanReadableConverter.IsTypeSupported(typeof(UnregisteredValue)));
        Assert.Equal("base", HumanReadableConverter.ConvertToString(value));

        DefineConverter(typeof(LateConverter), [typeof(LateDerived), typeof(UnregisteredValue)]);
        Assert.True(HumanReadableConverter.IsTypeSupported(typeof(UnregisteredValue)));
        Assert.Equal("late", HumanReadableConverter.ConvertToString(value));

        DefineConverter(typeof(DuplicateConverter), [typeof(LateDerived)]);
        Assert.Equal("late", HumanReadableConverter.ConvertToString(value));
    }

    [Fact]
    public void ConcurrentDiscoverySharesOneConverterForAllDeclaredTypes() {
        DefineConverter(typeof(CountedConverter), [typeof(CountedFirst), typeof(CountedSecond)]);
        Parallel.For(0, 32, i => {
            object value = i % 2 == 0 ? new CountedFirst() : new CountedSecond();
            Assert.Equal("counted", HumanReadableConverter.ConvertToString(value));
        });
        Assert.Equal(1, CountedConverter.Constructions);
    }

    [Fact]
    public void NullableAndCollectionConversionsMatchTheirSupportedTypes() {
        Assert.True(HumanReadableConverter.IsTypeSupported(typeof(int?)));
        Assert.True(HumanReadableConverter.TryConvertFromString<int?>(null, out int? nullValue));
        Assert.Null(nullValue);
        Assert.True(HumanReadableConverter.TryConvertFromString<int?>("42", out int? number));
        Assert.Equal(42, number);
        Assert.Equal(new[] { "first", "", "last" }, HumanReadableConverter.ValuesListFromString<string>(',', "first,,last"));
        Assert.Equal("first,,last", HumanReadableConverter.ValuesListToString(',', "first", null, "last"));
        Assert.Empty(HumanReadableConverter.ValuesListFromString<int>(',', ""));
    }

    [Fact]
    public void AnIncompatibleConverterResultIsReportedAsFailure() {
        Assert.False(HumanReadableConverter.TryConvertFromString<WrongResult>("text", out _));
        Assert.False(HumanReadableConverter.TryConvertFromString(typeof(WrongResult), "text", out object result));
        Assert.Null(result);
        Assert.Throws<InvalidOperationException>(() => HumanReadableConverter.ConvertFromString<WrongResult>("text"));
    }

    static void DefineConverter(Type baseConverter, Type[] targets) {
        AssemblyBuilder assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("DiscoveryConverter." + Guid.NewGuid().ToString("N")),
            AssemblyBuilderAccess.Run
        );
        TypeBuilder type = assembly.DefineDynamicModule("Test").DefineType("Discovered", TypeAttributes.Public, baseConverter);
        ConstructorInfo attribute = typeof(HumanReadableConverterAttribute).GetConstructor([typeof(Type[])]);
        type.SetCustomAttribute(new CustomAttributeBuilder(attribute, [targets]));
        type.DefineDefaultConstructor(MethodAttributes.Public);
        type.CreateType();
    }

    public class BaseValue { }
    public sealed class LateDerived : BaseValue { }
    public sealed class UnregisteredValue { }
    public sealed class CountedFirst { }
    public sealed class CountedSecond { }
    public struct WrongResult { }

    [HumanReadableConverter(typeof(BaseValue))]
    public sealed class BaseConverter : IHumanReadableConverter {
        public string ConvertToString(object value) => "base";
        public object ConvertFromString(Type type, string data) => null;
    }

    public class LateConverter : IHumanReadableConverter {
        public string ConvertToString(object value) => "late";
        public object ConvertFromString(Type type, string data) => null;
    }

    public class DuplicateConverter : IHumanReadableConverter {
        public string ConvertToString(object value) => "duplicate";
        public object ConvertFromString(Type type, string data) => null;
    }

    public class CountedConverter : IHumanReadableConverter {
        public static int Constructions;

        public CountedConverter() => Interlocked.Increment(ref Constructions);

        public string ConvertToString(object value) => "counted";
        public object ConvertFromString(Type type, string data) => null;
    }

    [HumanReadableConverter(typeof(WrongResult))]
    public sealed class WrongConverter : IHumanReadableConverter {
        public string ConvertToString(object value) => "";
        public object ConvertFromString(Type type, string data) => data;
    }
}
