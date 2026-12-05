namespace Game {
    public sealed class BlockTextureSlots {
        Dictionary<(BlockTextureKind Kind, string Role, string Variant), int> m_slots;

        public int DefaultSlot { get; private set; }
        public int TopSlot { get; private set; } = -1;
        public int SideSlot { get; private set; } = -1;
        public int BottomSlot { get; private set; } = -1;

        internal void Bind(BlockTextureBinding binding, int slot) {
            if (binding.Variant.Length == 0) {
                switch (binding.Kind, binding.Role) {
                    case (BlockTextureKind.Texture, _): DefaultSlot = slot; return;
                    case (BlockTextureKind.Face, "Top"): TopSlot = slot; return;
                    case (BlockTextureKind.Face, "Side"): SideSlot = slot; return;
                    case (BlockTextureKind.Face, "Bottom"): BottomSlot = slot; return;
                }
            }
            (m_slots ??= []).Add((binding.Kind, binding.Role, binding.Variant), slot);
        }

        public int GetFaceSlot(int face) {
            int slot = face switch {
                4 => TopSlot,
                5 => BottomSlot,
                >= 0 and < 4 => SideSlot,
                _ => -1
            };
            return slot >= 0 ? slot : DefaultSlot;
        }

        public int GetVariantSlot(string variant, int fallback = -1) =>
            GetSlot(BlockTextureKind.Texture, "", variant, fallback < 0 ? DefaultSlot : fallback);

        public int GetNamedFaceSlot(string face, int fallback = -1, string variant = "") {
            int slot = face switch {
                "Top" => TopSlot,
                "Side" => SideSlot,
                "Bottom" => BottomSlot,
                _ => -1
            };
            if (slot < 0) {
                slot = fallback < 0 ? DefaultSlot : fallback;
            }
            return GetSlot(BlockTextureKind.Face, face, variant, slot);
        }

        public int GetPartSlot(string part, int fallback = -1, string variant = "") =>
            GetSlot(BlockTextureKind.Part, part, variant, fallback < 0 ? DefaultSlot : fallback);

        public bool TryGetPartSlot(string part, out int slot) {
            slot = -1;
            return m_slots?.TryGetValue((BlockTextureKind.Part, part, ""), out slot) == true;
        }

        int GetSlot(BlockTextureKind kind, string role, string variant, int fallback) {
            if (m_slots == null) {
                return fallback;
            }
            if (m_slots.TryGetValue((kind, role, variant), out int slot)) {
                return slot;
            }
            return variant.Length > 0 && m_slots.TryGetValue((kind, role, ""), out slot) ? slot : fallback;
        }
    }
}
