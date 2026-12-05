namespace Game {
    internal readonly record struct DoorState(int Rotation, bool IsOpen, bool RightHanded) {
        const int RotationMask = 3;
        const int OpenBit = 1 << 2;
        const int LeftHingeBit = 1 << 3;

        public int HingeFace {
            get {
                int face = (Rotation + 3) & RotationMask;
                return RightHanded ? face : CellFace.OppositeFace(face);
            }
        }

        public static DoorState Read(int data) =>
            new(data & RotationMask, (data & OpenBit) != 0, (data & LeftHingeBit) == 0);

        public int Write(int data) =>
            (data & ~(RotationMask | OpenBit | LeftHingeBit)) | (Rotation & RotationMask)
            | (IsOpen ? OpenBit : 0) | (RightHanded ? 0 : LeftHingeBit);
    }
}
