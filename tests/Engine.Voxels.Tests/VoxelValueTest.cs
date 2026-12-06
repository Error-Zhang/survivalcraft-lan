using System.Runtime.CompilerServices;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests {
    public class VoxelValueTest {
        [Theory]
        [InlineData(0, 0, 0, 0x0UL)]
        [InlineData(0, 15, 0, 0xF000UL)]
        [InlineData(0xABC, 0xD, 0x12345, 0x12345DABCUL)]
        [InlineData(4095, 15, 262143, 0x3FFFFFFFFUL)]
        public void FieldsRoundTripWithStableLayout(int blockId, int light, int data, ulong packed) {
            VoxelValue value = new(blockId, light, data);

            Assert.Equal(packed, value.Packed);
            Assert.Equal(value, VoxelValue.FromPacked(packed));
            Assert.Equal(blockId, value.BlockId);
            Assert.Equal(light, value.Light);
            Assert.Equal(data, value.Data);
        }

        [Fact]
        public void DefaultIsAirAndUsesEightBytes() {
            VoxelValue value = default;

            Assert.Equal(new VoxelValue(0), value);
            Assert.Equal(0UL, value.Packed);
            Assert.Equal(sizeof(ulong), Unsafe.SizeOf<VoxelValue>());
        }

        [Theory]
        [InlineData(-1, 0, 0, "blockId")]
        [InlineData(4096, 0, 0, "blockId")]
        [InlineData(0, -1, 0, "light")]
        [InlineData(0, 16, 0, "light")]
        [InlineData(0, 0, -1, "data")]
        [InlineData(0, 0, 262144, "data")]
        public void RejectsOutOfRangeFields(int blockId, int light, int data, string parameterName) {
            Assert.Throws<ArgumentOutOfRangeException>(parameterName, () => new VoxelValue(blockId, light, data));
        }

        [Theory]
        [InlineData(1UL << 34)]
        [InlineData(ulong.MaxValue)]
        public void RejectsPackedValuesWithReservedBits(ulong packed) {
            Assert.Throws<ArgumentOutOfRangeException>("packed", () => VoxelValue.FromPacked(packed));
        }
    }
}