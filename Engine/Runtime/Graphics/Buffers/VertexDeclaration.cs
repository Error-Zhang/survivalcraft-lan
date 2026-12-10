namespace Engine.Graphics {
    public class VertexDeclaration : IEquatable<VertexDeclaration> {
        public readonly VertexElement[] m_elements;

        static readonly List<VertexElement[]> s_allElements = [];
        static readonly Lock s_cacheLock = new();

        public static int CachedDeclarationCount {
            get {
                lock (s_cacheLock) {
                    return s_allElements.Count;
                }
            }
        }

        public ReadOnlyList<VertexElement> VertexElements => new(m_elements);

        public int VertexStride { get; }

        public VertexDeclaration(params VertexElement[] elements) : this(true, elements) { }

        public VertexDeclaration(bool useCache = true, params VertexElement[] elements) {
            ArgumentNullException.ThrowIfNull(elements);
            if (elements.Length == 0) {
                throw new ArgumentException("There must be at least one VertexElement.");
            }
            foreach (VertexElement vertexElement in elements) {
                if (vertexElement.Offset < 0) {
                    vertexElement.Offset = VertexStride;
                }
                VertexStride = MathUtils.Max(VertexStride, checked(vertexElement.Offset + vertexElement.Format.GetSize()));
            }
            if (!useCache) {
                m_elements = elements.ToArray();
                return;
            }
            lock (s_cacheLock) {
                foreach (VertexElement[] element in s_allElements) {
                    if (elements.SequenceEqual(element)) {
                        m_elements = element;
                        break;
                    }
                }
                if (m_elements == null) {
                    m_elements = elements.ToArray();
                    s_allElements.Add(m_elements);
                }
            }
        }

        public override int GetHashCode() => m_elements.GetHashCode();

        public override bool Equals(object other) => other is VertexDeclaration && Equals((VertexDeclaration)other);

        public bool Equals(VertexDeclaration other) => (object)other != null && m_elements == other.m_elements;

        public static bool operator ==(VertexDeclaration vd1, VertexDeclaration vd2) => vd1?.Equals(vd2) ?? ((object)vd2 == null);

        public static bool operator !=(VertexDeclaration vd1, VertexDeclaration vd2) => !(vd1 == vd2);
    }
}
