namespace Engine.Serialization {
    public class BinaryInputArchive : InputArchive {
        readonly Dictionary<int, string> m_stringIds = [];

        readonly BinaryArchiveStream<EngineBinaryReader> m_stream = new(stream => new EngineBinaryReader(stream, leaveOpen: true));
        EngineBinaryReader Reader => m_stream.ReaderOrWriter;

        public bool Use7BitInts = true;

        public Stream Stream => Reader.BaseStream;

        public BinaryInputArchive(Stream stream, int version = 0, object context = null) : this(stream, false, version, context) { }

        public BinaryInputArchive(Stream stream, bool leaveOpen, int version = 0, object context = null) : base(version, context) =>
            m_stream.Reset(stream, leaveOpen);

        public void Reset(Stream stream, int version = 0, object context = null) => Reset(stream, false, version, context);

        public void Reset(Stream stream, bool leaveOpen, int version = 0, object context = null) {
            m_stream.Reset(stream, leaveOpen);
            m_stringIds.Clear();
            base.Reset(version, context);
        }

        public override void Dispose() => m_stream.Dispose();

        public override void Serialize(string name, ref sbyte value) {
            value = Reader.ReadSByte();
        }

        public override void Serialize(string name, ref byte value) {
            value = Reader.ReadByte();
        }

        public override void Serialize(string name, ref short value) {
            value = Reader.ReadInt16();
        }

        public override void Serialize(string name, ref ushort value) {
            value = Reader.ReadUInt16();
        }

        public override void Serialize(string name, ref int value) {
            value = Use7BitInts ? Reader.Read7BitEncodedInt() : Reader.ReadInt32();
        }

        public override void Serialize(string name, ref uint value) {
            value = Reader.ReadUInt32();
        }

        public override void Serialize(string name, ref long value) {
            value = Reader.ReadInt64();
        }

        public override void Serialize(string name, ref ulong value) {
            value = Reader.ReadUInt64();
        }

        public override void Serialize(string name, ref float value) {
            value = Reader.ReadSingle();
        }

        public override void Serialize(string name, ref double value) {
            value = Reader.ReadDouble();
        }

        public override void Serialize(string name, ref bool value) {
            value = Reader.ReadBoolean();
        }

        public override void Serialize(string name, ref char value) {
            value = Reader.ReadChar();
        }

        public override void Serialize(string name, ref string value) {
            int num = Reader.Read7BitEncodedInt();
            if (num == 0) {
                value = null;
            }
            else if (!m_stringIds.TryGetValue(num, out string value2)) {
                value = Reader.ReadString();
                m_stringIds.Add(num, value);
            }
            else {
                value = value2;
            }
        }

        public override void Serialize(string name, ref byte[] value) {
            int length = Reader.Read7BitEncodedInt();
            if (length < 0) {
                throw new InvalidDataException("二进制归档中的数组长度不能为负数。");
            }
            value = Reader.ReadBytesExactly(length);
        }

        public override void Serialize(string name, int length, ref byte[] value) => value = Reader.ReadBytesExactly(length);

        public override void SerializeCollection<T>(string name, ICollection<T> collection) {
            SerializeData serializeData = GetSerializeData(typeof(T), true);
            using IEnumerator<T> enumerator = collection.Count > 0 ? collection.GetEnumerator() : null;
            int count = ReadItemCount();
            bool flag = true;
            for (int i = 0; i < count; i++) {
                if (flag
                    && enumerator != null
                    && enumerator.MoveNext()) {
                    T value2 = enumerator.Current;
                    ReadObject(null, serializeData, ref value2, false);
                    continue;
                }
                T value3 = default;
                ReadObject(null, serializeData, ref value3, true);
                collection.Add(value3);
                flag = false;
            }
        }

        public override void SerializeDictionary<K, V>(string name, IDictionary<K, V> dictionary) {
            SerializeData serializeData = GetSerializeData(typeof(K), true);
            SerializeData serializeData2 = GetSerializeData(typeof(V), true);
            int count = ReadItemCount();
            for (int i = 0; i < count; i++) {
                K key = default;
                ReadObject(null, serializeData, ref key, true);
                ReadDictionaryValue(null, serializeData2, dictionary, key);
            }
        }

        int ReadItemCount() {
            int count = 0;
            Serialize(null, ref count);
            return count >= 0 ? count : throw new InvalidDataException("二进制归档中的集合长度不能为负数。");
        }

        public override void ReadObjectInfo(out int? objectId, out bool isReference, out Type runtimeType) {
            int header = 0;
            Serialize(null, ref header);
            isReference = (header & BinaryObjectHeader.Definition) == 0;
            objectId = (header & BinaryObjectHeader.HasId) != 0 ? header >> BinaryObjectHeader.IdShift : null;
            bool hasType = (header & BinaryObjectHeader.HasType) != 0;
            if (header < 0 || (isReference && (!objectId.HasValue || hasType))) {
                throw new InvalidDataException("二进制归档中的对象头无效。");
            }
            runtimeType = null;
            if (hasType) {
                string typeName = null;
                Serialize(null, ref typeName);
                runtimeType = TypeCache.FindType(typeName, false, true);
            }
        }
    }
}

