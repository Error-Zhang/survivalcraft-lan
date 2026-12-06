using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Engine.Serialization {
    public class XmlOutputArchive : OutputArchive {
        public XElement Node { get; private set; }

        public XmlOutputArchive(string rootNodeName, int version = 0, object context = null) : this(new XElement(rootNodeName), version, context) { }

        public XmlOutputArchive(XElement node, int version = 0, object context = null) : base(version, context) {
            ArgumentNullException.ThrowIfNull(node);
            Node = node;
        }

        public void Reset(XElement node, int version = 0, object context = null) {
            Node = node ?? throw new ArgumentNullException(nameof(node));
            Reset(version, context);
        }

        public override void Serialize(string name, sbyte value) {
            Serialize(name, value.ToString(CultureInfo.InvariantCulture));
        }

        public override void Serialize(string name, byte value) {
            Serialize(name, value.ToString(CultureInfo.InvariantCulture));
        }

        public override void Serialize(string name, short value) {
            Serialize(name, value.ToString(CultureInfo.InvariantCulture));
        }

        public override void Serialize(string name, ushort value) {
            Serialize(name, value.ToString(CultureInfo.InvariantCulture));
        }

        public override void Serialize(string name, int value) {
            Serialize(name, value.ToString(CultureInfo.InvariantCulture));
        }

        public override void Serialize(string name, uint value) {
            Serialize(name, value.ToString(CultureInfo.InvariantCulture));
        }

        public override void Serialize(string name, long value) {
            Serialize(name, value.ToString(CultureInfo.InvariantCulture));
        }

        public override void Serialize(string name, ulong value) {
            Serialize(name, value.ToString(CultureInfo.InvariantCulture));
        }

        public override void Serialize(string name, float value) {
            Serialize(name, value.ToString("R", CultureInfo.InvariantCulture));
        }

        public override void Serialize(string name, double value) {
            Serialize(name, value.ToString("R", CultureInfo.InvariantCulture));
        }

        public override void Serialize(string name, bool value) {
            Serialize(name, value ? "True" : "False");
        }

        public override void Serialize(string name, char value) {
            Serialize(name, value.ToString());
        }

        public override void Serialize(string name, string value) {
            if (name == null) {
                Node.SetValue(value ?? string.Empty);
            }
            else {
                Node.SetAttributeValue(name, value ?? string.Empty);
            }
        }

        public override void Serialize(string name, byte[] value) {
            Serialize(name, Convert.ToBase64String(value));
        }

        public override void Serialize(string name, int length, byte[] value) {
            if (value.Length != length) {
                throw new InvalidOperationException("Invalid fixed array length.");
            }
            Serialize(name, Convert.ToBase64String(value));
        }

        public override void SerializeCollection<T>(string name, Func<T, string> itemNameFunc, IEnumerable<T> collection) {
            XElement previous = Node;
            try {
                EnterNode(name, false);
                XElement parent = Node;
                SerializeData serializeData = GetSerializeData(typeof(T), true);
                using IEnumerator<XElement> enumerator = parent.Elements().GetEnumerator();
                bool useExisting = true;
                foreach (T item in collection) {
                    string itemName = itemNameFunc != null ? itemNameFunc(item) : "Item";
                    Node = parent;
                    if (useExisting && enumerator.MoveNext()) {
                        Node = enumerator.Current;
                    }
                    else {
                        EnterNode(itemName, true);
                        useExisting = false;
                    }
                    WriteObject(null, serializeData, item);
                }
            }
            finally {
                Node = previous;
            }
        }

        public override void SerializeDictionary<K, V>(string name, IDictionary<K, V> dictionary) {
            XElement previous = Node;
            try {
                EnterNode(name, false);
                XElement parent = Node;
                SerializeData keyData = GetSerializeData(typeof(K), true);
                SerializeData valueData = GetSerializeData(typeof(V), true);
                foreach ((K key, V value) in dictionary) {
                    Node = parent;
                    if (keyData.IsHumanReadableSupported) {
                        string keyName = XmlConvert.EncodeLocalName(HumanReadableConverter.ConvertToString(key));
                        EnterNode(keyName, true);
                        WriteObject(null, valueData, value);
                    }
                    else {
                        EnterNode("e", true);
                        WriteObject("k", keyData, key);
                        WriteObject("v", valueData, value);
                    }
                }
            }
            finally {
                Node = previous;
            }
        }

        public override void WriteObjectInfo(int? objectId, bool isReference, Type runtimeType) {
            Node.SetAttributeValue("_ref", null);
            Node.SetAttributeValue("_def", null);
            Node.SetAttributeValue("_type", null);
            if (isReference) {
                Node.SetAttributeValue("_ref", objectId?.ToString(CultureInfo.InvariantCulture));
                return;
            }
            Node.SetAttributeValue("_def", objectId?.ToString(CultureInfo.InvariantCulture));
            if (runtimeType != null) {
                Node.SetAttributeValue("_type", TypeCache.GetShortTypeName(runtimeType.FullName));
            }
        }

        protected override void WriteObject(string name, SerializeData staticSerializeData, object value) {
            if (staticSerializeData.IsHumanReadableSupported) {
                Serialize(name, value != null ? HumanReadableConverter.ConvertToString(value) : string.Empty);
                return;
            }
            XElement previous = Node;
            try {
                EnterNode(name, false);
                base.WriteObject(name, staticSerializeData, value);
            }
            finally {
                Node = previous;
            }
        }

        protected override void WriteObject<T>(string name, SerializeData staticSerializeData, T value) =>
            WriteObject(name, staticSerializeData, (object)value);

        void EnterNode(string name, bool createNewNode) {
            if (name != null) {
                if (createNewNode) {
                    XElement xElement = new(name);
                    Node.Add(xElement);
                    Node = xElement;
                    return;
                }
                XElement xElement2 = Node.Element(name);
                if (xElement2 == null) {
                    xElement2 = new XElement(name);
                    Node.Add(xElement2);
                }
                Node = xElement2;
            }
        }

        public static void RemoveUnusedDefs(XElement node) {
            HashSet<int> set = new();
            FindUsedDefs(node, set);
            RemoveUnusedDefs(node, set);
        }

        static void RemoveUnusedDefs(XElement node, HashSet<int> set) {
            foreach (XElement item in node.Elements()) {
                RemoveUnusedDefs(item, set);
            }
            XAttribute xAttribute = node.Attribute("_def");
            if (xAttribute != null
                && (!int.TryParse(xAttribute.Value, CultureInfo.InvariantCulture, out int objectId) || !set.Contains(objectId))) {
                xAttribute.Remove();
            }
        }

        static void FindUsedDefs(XElement node, HashSet<int> set) {
            foreach (XElement item in node.Elements()) {
                FindUsedDefs(item, set);
            }
            XAttribute xAttribute = node.Attribute("_ref");
            if (xAttribute != null) {
                set.Add(int.Parse(xAttribute.Value, CultureInfo.InvariantCulture));
            }
        }
    }
}
