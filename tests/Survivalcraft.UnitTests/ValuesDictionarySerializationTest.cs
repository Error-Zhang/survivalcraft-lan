using Engine;
using Engine.Serialization;
using MessagePack;
using System.Text.Json;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ValuesDictionarySerializationTest {
    [Fact]
    public void MessagePackInteroperatesWithTheObjectMapEncoding() {
        Dictionary<string, object> values = new() {
            ["bool"] = true,
            ["sbyte"] = sbyte.MinValue,
            ["byte"] = byte.MaxValue,
            ["short"] = short.MinValue,
            ["ushort"] = ushort.MaxValue,
            ["int"] = int.MinValue,
            ["uint"] = uint.MaxValue,
            ["long"] = long.MinValue,
            ["ulong"] = ulong.MaxValue,
            ["float"] = 1.25f,
            ["double"] = double.NegativeInfinity,
            ["char"] = '雾',
            ["string"] = "Infinity / 世界",
            ["vector"] = new Vector3(1.25f, -2f, 3.5f),
            ["decimal"] = 12.75m
        };
        Dictionary<object, object> legacy = [];
        ValuesDictionary nested = new();
        foreach ((string key, object value) in values) {
            Type type = value.GetType();
            legacy.Add(key, new object[] {
                TypeCache.GetShortTypeName(type.FullName),
                type.IsPrimitive || type == typeof(string) ? value : HumanReadableConverter.ConvertToString(value)
            });
            nested.SetValue(key, value);
        }
        nested.SetValue<object>("omitted", null);
        ValuesDictionary root = new() { { "nested", nested }, { "empty", new ValuesDictionary() } };

        byte[] legacyBytes = MessagePackSerializer.Serialize(new Dictionary<object, object> {
            ["nested"] = legacy,
            ["empty"] = new Dictionary<object, object>()
        });
        ValuesDictionary imported = new();
        imported.ApplyOverridesUseMessagePack(legacyBytes);
        byte[] newBytes = root.ToMessagePack();
        Assert.Equal(legacyBytes, newBytes);
        Dictionary<object, object> decoded = MessagePackSerializer.Deserialize<Dictionary<object, object>>(newBytes);
        Assert.Equal(legacy.Count, Assert.IsType<Dictionary<object, object>>(decoded["nested"]).Count);

        foreach ((string key, object expected) in values) {
            Assert.Equal(expected, imported.GetValue<ValuesDictionary>("nested")[key]);
        }
        Assert.Empty(imported.GetValue<ValuesDictionary>("empty"));
        Assert.Empty(Assert.IsType<Dictionary<object, object>>(decoded["empty"]));
    }

    [Fact]
    public void InvalidNestedValueLeavesExistingEntriesUntouched() {
        ValuesDictionary inner = new() { { "Keep", 3 } };
        ValuesDictionary root = new() { { "Existing", inner }, { "Flag", false } };
        Dictionary<object, object> overrides = new() {
            ["Flag"] = new object[] { "bool", true },
            ["Existing"] = new Dictionary<object, object> {
                ["Keep"] = new object[] { "int", 9 },
                ["Broken"] = new object[] { "int", "invalid number" }
            }
        };
        byte[] invalid = MessagePackSerializer.Serialize(overrides);

        Assert.Throws<FormatException>(() => root.ApplyOverridesUseMessagePack(invalid));

        Assert.False(root.GetValue<bool>("Flag"));
        Assert.Same(inner, root["Existing"]);
        Assert.Equal(3, inner.GetValue<int>("Keep"));
        Assert.False(inner.ContainsKey("Broken"));
    }

    [Fact]
    public void SuccessfulNestedOverridePreservesExistingDictionaryIdentityAndValues() {
        ValuesDictionary inner = new() { { "Keep", 3 }, { "Overwrite", 4 } };
        ValuesDictionary root = new() { { "Existing", inner } };
        ValuesDictionary overrides = new() {
            { "Existing", new ValuesDictionary { { "Overwrite", 5 }, { "Added", "value" } } },
            { "New", new ValuesDictionary { { "Record", 1L } } }
        };

        root.ApplyOverridesUseMessagePack(overrides.ToMessagePack());

        Assert.Same(inner, root["Existing"]);
        Assert.Equal(3, inner.GetValue<int>("Keep"));
        Assert.Equal(5, inner.GetValue<int>("Overwrite"));
        Assert.Equal("value", inner.GetValue<string>("Added"));
        Assert.Equal(1L, root.GetValue<ValuesDictionary>("New").GetValue<long>("Record"));
    }

    [Fact]
    public void JsonRoundTripPreservesNonFiniteNumbersAndInfinityInsideStrings() {
        ValuesDictionary source = new() {
            { "InfinityKeys", "The quote \"Infinity\" should be preserved" },
            { "positive", double.PositiveInfinity },
            { "negative", float.NegativeInfinity },
            { "nan", double.NaN }
        };
        ValuesDictionary target = new();
        string json = source.ToJsonText();
        using JsonDocument document = JsonDocument.Parse(json);
        Assert.Equal("Infinity", document.RootElement.GetProperty("positive")[1].GetString());

        target.ApplyOverridesUseJson(json, out byte[] data);

        Assert.NotEmpty(data);
        Assert.Equal(source.GetValue<string>("InfinityKeys"), target.GetValue<string>("InfinityKeys"));
        Assert.Equal(double.PositiveInfinity, target.GetValue<double>("positive"));
        Assert.Equal(float.NegativeInfinity, target.GetValue<float>("negative"));
        Assert.True(double.IsNaN(target.GetValue<double>("nan")));
    }

    [Fact]
    public void JsonReadsUnquotedNonFiniteNumbersWithoutChangingQuotedText() {
        const string json = """
            {"Infinity":["string","Quote \"Infinity\", path \\NaN"],"Positive":["double",Infinity],"Negative":["float",-Infinity],"Missing":["double",NaN]}
            """;
        ValuesDictionary target = new();

        target.ApplyOverridesUseJson(json, out _);

        Assert.Equal("Quote \"Infinity\", path \\NaN", target.GetValue<string>("Infinity"));
        Assert.Equal(double.PositiveInfinity, target.GetValue<double>("Positive"));
        Assert.Equal(float.NegativeInfinity, target.GetValue<float>("Negative"));
        Assert.True(double.IsNaN(target.GetValue<double>("Missing")));
    }
}
