namespace Engine.Serialization {
    public class BinaryOutputArchive : OutputArchive {
        readonly Dictionary<string, int> m_stringIds = new(StringComparer.Ordinal);

        readonly BinaryArchiveStream<EngineBinaryWriter> m_stream = new(stream => new EngineBinaryWriter(stream, leaveOpen: true));
        EngineBinaryWriter Writer => m_stream.ReaderOrWriter;

        public bool Use7BitInts = true;

        public Stream Stream => Writer.BaseStream;

        public BinaryOutputArchive(Stream stream, int version = 0, object context = null) : this(stream, false, version, context) { }

        public BinaryOutputArchive(Stream stream, bool leaveOpen, int version = 0, object context = null) : base(version, context) =>
            m_stream.Reset(stream, leaveOpen);

        public void Reset(Stream stream, int version = 0, object context = null) => Reset(stream, false, version, context);

        public void Reset(Stream stream, bool leaveOpen, int version = 0, object context = null) {
            m_stream.Reset(stream, leaveOpen);
            m_stringIds.Clear();
            base.Reset(version, context);
        }

        public override void Dispose() => m_stream.Dispose();

        public override void Serialize(string name, sbyte value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, byte value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, short value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, ushort value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, int value) {
            if (Use7BitInts) {
                Writer.Write7BitEncodedInt(value);
            }
            else {
                Writer.Write(value);
            }
        }

        public override void Serialize(string name, uint value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, long value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, ulong value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, float value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, double value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, bool value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, char value) {
            Writer.Write(value);
        }

        public override void Serialize(string name, string value) {
            if (value == null) {
                Writer.Write7BitEncodedInt(0);
            }
            else if (!m_stringIds.TryGetValue(value, out int value2)) {
                value2 = m_stringIds.Count + 1;
                m_stringIds.Add(value, value2);
                Writer.Write7BitEncodedInt(value2);
                Writer.Write(value);
            }
            else {
                Writer.Write7BitEncodedInt(value2);
            }
        }

        public override void Serialize(string name, byte[] value) {
            Writer.Write7BitEncodedInt(value.Length);
            Writer.Write(value);
        }

        public override void Serialize(string name, int length, byte[] value) {
            if (value.Length != length) {
                throw new InvalidOperationException("Invalid fixed array length.");
            }
            Writer.Write(value, 0, length);
        }

        public override void SerializeCollection<T>(string name, Func<T, string> itemNameFunc, IEnumerable<T> collection) {
            SerializeData serializeData = GetSerializeData(typeof(T), true);
            if (collection is IList<T> { Count: var count } list) {
                Serialize(null, count);
                for (int i = 0; i < count; i++) {
                    WriteObject(null, serializeData, list[i]);
                }
                return;
            }
            T[] snapshot = collection.ToArray();
            Serialize(null, snapshot.Length);
            foreach (T item in snapshot) {
                WriteObject(null, serializeData, item);
            }
        }

        public override void SerializeDictionary<K, V>(string name, IDictionary<K, V> dictionary) {
            SerializeData serializeData = GetSerializeData(typeof(K), true);
            SerializeData serializeData2 = GetSerializeData(typeof(V), true);
            Serialize(null, dictionary.Count);
            foreach (KeyValuePair<K, V> item in dictionary) {
                WriteObject(null, serializeData, item.Key);
                WriteObject(null, serializeData2, item.Value);
            }
        }

        public override void WriteObjectInfo(int? objectId, bool isReference, Type runtimeType) {
            if (objectId is < 0 or > BinaryObjectHeader.MaxId || (isReference && (!objectId.HasValue || runtimeType != null))) {
                throw new ArgumentException("二进制归档中的对象头无效。");
            }
            int header = isReference ? 0 : BinaryObjectHeader.Definition;
            if (objectId.HasValue) {
                header |= BinaryObjectHeader.HasId | (objectId.Value << BinaryObjectHeader.IdShift);
            }
            if (runtimeType != null) {
                header |= BinaryObjectHeader.HasType;
            }
            Serialize(null, header);
            if (runtimeType != null) {
                Serialize(null, runtimeType.FullName);
            }
        }
    }
}

