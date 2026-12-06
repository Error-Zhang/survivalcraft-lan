using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Engine.Serialization {
    public class XmlInputArchive : InputArchive {
        public XElement Node { get; private set; }

        public XmlInputArchive(XElement node, int version = 0, object context = null) : base(version, context) {
            ArgumentNullException.ThrowIfNull(node);
            Node = node;
        }

        public void Reset(XElement node, int version = 0, object context = null) {
            Node = node ?? throw new ArgumentNullException(nameof(node));
            Reset(version, context);
        }

        public override void Serialize(string name, ref sbyte value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = sbyte.Parse(value2, CultureInfo.InvariantCulture);
        }

        public override void Serialize(string name, ref byte value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = byte.Parse(value2, CultureInfo.InvariantCulture);
        }

        public override void Serialize(string name, ref short value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = short.Parse(value2, CultureInfo.InvariantCulture);
        }

        public override void Serialize(string name, ref ushort value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = ushort.Parse(value2, CultureInfo.InvariantCulture);
        }

        public override void Serialize(string name, ref int value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = int.Parse(value2, CultureInfo.InvariantCulture);
        }

        public override void Serialize(string name, ref uint value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = uint.Parse(value2, CultureInfo.InvariantCulture);
        }

        public override void Serialize(string name, ref long value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = long.Parse(value2, CultureInfo.InvariantCulture);
        }

        public override void Serialize(string name, ref ulong value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = ulong.Parse(value2, CultureInfo.InvariantCulture);
        }

        public override void Serialize(string name, ref float value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = float.Parse(value2, CultureInfo.InvariantCulture);
        }

        public override void Serialize(string name, ref double value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = double.Parse(value2, CultureInfo.InvariantCulture);
        }

        public override void Serialize(string name, ref bool value) {
            string value2 = null;
            Serialize(name, ref value2);
            if (string.Equals(value2, "False", StringComparison.OrdinalIgnoreCase)) {
                value = false;
                return;
            }
            if (string.Equals(value2, "True", StringComparison.OrdinalIgnoreCase)) {
                value = true;
                return;
            }
            throw new InvalidOperationException($"Cannot convert string \"{value2}\" to a Boolean.");
        }

        public override void Serialize(string name, ref char value) {
            string value2 = null;
            Serialize(name, ref value2);
            if (value2.Length == 1) {
                value = value2[0];
                return;
            }
            throw new InvalidOperationException($"Cannot convert string \"{value2}\" to a Char.");
        }

        public override void Serialize(string name, ref string value) {
            if (name != null) {
                XAttribute xAttribute = Node.Attribute(name);
                if (xAttribute == null) {
                    throw new InvalidOperationException($"Required XML node \"{name}\" not found.");
                }
                value = xAttribute.Value;
            }
            else {
                value = Node.Value;
            }
        }

        public override void Serialize(string name, ref byte[] value) {
            string value2 = null;
            Serialize(name, ref value2);
            value = Convert.FromBase64String(value2);
        }

        public override void Serialize(string name, int length, ref byte[] value) {
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            byte[] result = null;
            Serialize(name, ref result);
            if (result.Length != length) {
                throw new InvalidDataException("XML 归档中的数组长度与预期不符。");
            }
            value = result;
        }

        public override void SerializeCollection<T>(string name, ICollection<T> collection) {
            XElement previous = Node;
            try {
                EnterNode(name);
                SerializeData serializeData = GetSerializeData(typeof(T), true);
                using IEnumerator<T> enumerator = collection.Count > 0 ? collection.GetEnumerator() : null;
                bool useExisting = enumerator != null;
                foreach (XElement item in Node.Elements()) {
                    Node = item;
                    if (useExisting && enumerator.MoveNext()) {
                        T value = enumerator.Current;
                        ReadObject(null, serializeData, ref value, false);
                    }
                    else {
                        T value = default;
                        ReadObject(null, serializeData, ref value, true);
                        collection.Add(value);
                        useExisting = false;
                    }
                }
            }
            finally {
                Node = previous;
            }
        }

        public override void SerializeDictionary<K, V>(string name, IDictionary<K, V> dictionary) {
            XElement previous = Node;
            try {
                EnterNode(name);
                SerializeData keyData = GetSerializeData(typeof(K), true);
                SerializeData valueData = GetSerializeData(typeof(V), true);
                foreach (XElement item in Node.Elements()) {
                    Node = item;
                    if (keyData.IsHumanReadableSupported) {
                        string text = XmlConvert.DecodeName(item.Name.LocalName);
                        K key = (K)HumanReadableConverter.ConvertFromString(typeof(K), text);
                        ReadDictionaryValue(null, valueData, dictionary, key);
                    }
                    else {
                        K key = default;
                        ReadObject("k", keyData, ref key, true);
                        ReadDictionaryValue("v", valueData, dictionary, key);
                    }
                }
            }
            finally {
                Node = previous;
            }
        }

        public override void ReadObjectInfo(out int? objectId, out bool isReference, out Type runtimeType) {
            XAttribute xAttribute = Node.Attribute("_ref");
            if (xAttribute != null) {
                runtimeType = null;
                isReference = true;
                objectId = int.Parse(xAttribute.Value, CultureInfo.InvariantCulture);
                return;
            }
            XAttribute xAttribute2 = Node.Attribute("_def");
            objectId = xAttribute2?.Value is { Length: > 0 } id ? int.Parse(id, CultureInfo.InvariantCulture) : null;
            XAttribute xAttribute3 = Node.Attribute("_type");
            if (xAttribute3 != null) {
                runtimeType = TypeCache.FindType(xAttribute3.Value, false, true);
            }
            else {
                runtimeType = null;
            }
            isReference = false;
        }

        protected override void ReadObject(string name, SerializeData staticSerializeData, ref object value, bool allowOverwriteOfExistingObject) {
            if (staticSerializeData.IsHumanReadableSupported) {
                string value2 = null;
                Serialize(name, ref value2);
                value = HumanReadableConverter.ConvertFromString(staticSerializeData.Type, value2);
            }
            else {
                XElement previous = Node;
                try {
                    EnterNode(name);
                    base.ReadObject(name, staticSerializeData, ref value, allowOverwriteOfExistingObject);
                }
                finally {
                    Node = previous;
                }
            }
        }

        protected override void ReadObject<T>(string name, SerializeData staticSerializeData, ref T value, bool allowOverwriteOfExistingObject) {
            object value2 = value;
            ReadObject(name, staticSerializeData, ref value2, allowOverwriteOfExistingObject);
            value = (T)value2;
        }

        void EnterNode(string name) {
            if (name != null) {
                XElement xElement = Node.Element(name);
                Node = xElement ?? throw new InvalidOperationException($"XML element \"{name}\" not found.");
            }
        }

    }
}
