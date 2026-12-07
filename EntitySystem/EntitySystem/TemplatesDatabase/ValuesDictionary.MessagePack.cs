using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Engine.Serialization;
using MessagePack;
using MessagePack.Formatters;

namespace TemplatesDatabase {
    public partial class ValuesDictionary {
        static readonly MessagePackSerializerOptions s_messagePackOptions =
            MessagePackSerializerOptions.Standard.WithSecurity(MessagePackSecurity.UntrustedData);
        static readonly MessagePackSerializerOptions s_messagePackWriteOptions =
            s_messagePackOptions.WithResolver(new ValuesDictionaryFormatter());

        // 使用序列化器自己的缓冲池，直接把字典写入 MessagePack 输出。
        sealed class ValuesDictionaryFormatter : IMessagePackFormatter<ValuesDictionary>, IFormatterResolver {
            public IMessagePackFormatter<T> GetFormatter<T>() => this as IMessagePackFormatter<T>;

            public void Serialize(ref MessagePackWriter writer, ValuesDictionary value, MessagePackSerializerOptions options) =>
                value.WriteMessagePack(ref writer);

            public ValuesDictionary Deserialize(ref MessagePackReader reader, MessagePackSerializerOptions options) =>
                ReadMessagePack(ref reader);
        }

        public byte[] ToMessagePack() => MessagePackSerializer.Serialize(this, s_messagePackWriteOptions);

        void WriteMessagePack(ref MessagePackWriter writer) {
            int count = m_dictionary.Count;
            foreach (object value in m_dictionary.Values) {
                if (value == null) {
                    count--;
                }
            }
            writer.WriteMapHeader(count);
            foreach ((string key, object value) in m_dictionary) {
                if (value == null) {
                    continue;
                }
                writer.Write(key);
                if (value is ValuesDictionary nested) {
                    nested.WriteMessagePack(ref writer);
                    continue;
                }
                Type type = value.GetType();
                writer.WriteArrayHeader(2);
                writer.Write(TypeCache.GetShortTypeName(type.FullName));
                if (type.IsPrimitive || type == typeof(string)) {
                    PrimitiveObjectFormatter.Instance.Serialize(ref writer, value, s_messagePackOptions);
                }
                else {
                    writer.Write(HumanReadableConverter.ConvertToString(value));
                }
            }
        }

        public void ApplyOverridesUseMessagePack(byte[] messagePackData) {
            ArgumentNullException.ThrowIfNull(messagePackData);
            MessagePackReader reader = new(messagePackData);
            ValuesDictionary overrides = ReadMessagePack(ref reader);
            if (!reader.End) {
                throw new InvalidDataException("实体模板映射后存在多余数据。");
            }
            // 完整验证并转换后才更新当前模板，已有子字典保留模板信息和引用。
            ApplyDecodedOverrides(overrides);
        }

        static ValuesDictionary ReadMessagePack(ref MessagePackReader reader) {
            s_messagePackOptions.Security.DepthStep(ref reader);
            try {
                ValuesDictionary overrides = new();
                int count = reader.ReadMapHeader();
                for (int i = 0; i < count; i++) {
                    string key = reader.ReadString() ?? throw new InvalidDataException("实体模板的键不能为空。");
                    object value = reader.NextMessagePackType == MessagePackType.Map
                        ? ReadMessagePack(ref reader)
                        : ReadTypedValue(ref reader);
                    if (!overrides.TryAdd(key, value)) {
                        throw new InvalidDataException($"实体模板包含重复键“{key}”。");
                    }
                }
                return overrides;
            }
            finally {
                reader.Depth--;
            }
        }

        static object ReadTypedValue(ref MessagePackReader reader) {
            if (reader.ReadArrayHeader() != 2) {
                throw new InvalidDataException("实体模板值需要包含类型名和值。");
            }
            string typeName = reader.ReadString() ?? throw new InvalidDataException("实体模板的类型名不能为空。");
            Type type = TypeCache.FindType(typeName, skipSystemAssemblies: false, throwIfNotFound: true);
            if (reader.NextMessagePackType is not (MessagePackType.Nil or MessagePackType.Boolean or MessagePackType.Integer
                or MessagePackType.Float or MessagePackType.String)) {
                throw new InvalidDataException("实体模板的类型值需要是标量。");
            }
            object value = PrimitiveObjectFormatter.Instance.Deserialize(ref reader, s_messagePackOptions);
            if ((type == typeof(float) || type == typeof(double)) && value is "Infinity" or "-Infinity" or "NaN") {
                return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
            }
            if (type.IsPrimitive || type == typeof(string)) {
                return value?.GetType() == type ? value : Convert.ChangeType(value, type);
            }
            return HumanReadableConverter.ConvertFromString(type,
                value?.ToString() ?? throw new InvalidDataException("实体模板的转换值不能为空。"));
        }

        void ApplyDecodedOverrides(ValuesDictionary overrides) {
            foreach ((string key, object value) in overrides.m_dictionary) {
                if (value is ValuesDictionary nested && GetValue<object>(key, null) is ValuesDictionary existing) {
                    existing.ApplyDecodedOverrides(nested);
                }
                else {
                    SetValue(key, value);
                }
            }
        }
    }
}
