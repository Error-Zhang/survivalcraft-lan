using Engine;
using Engine.Graphics;

namespace Game {
    public class SkyPrimitiveRender {
        public SkyShader Shader;

        public SkyShader ShaderAlphaTest;

        public Camera Camera;

        public void Textured_FlushWithCurrentStateAndShader(BaseTexturedBatch baseTexturedBatch, Shader shader, bool clearAfterFlush = true) {
            int num = 0;
            int num2 = baseTexturedBatch.TriangleIndices.Count;
            while (num2 > 0) {
                int num3 = MathUtils.Min(num2, 196605);
                Display.DrawUserIndexed(
                    PrimitiveType.TriangleList,
                    shader,
                    VertexPositionColorTexture.VertexDeclaration,
                    baseTexturedBatch.TriangleVertices.Array,
                    0,
                    baseTexturedBatch.TriangleVertices.Count,
                    baseTexturedBatch.TriangleIndices.Array,
                    num,
                    num3
                );
                num += num3;
                num2 -= num3;
            }
            if (clearAfterFlush) {
                baseTexturedBatch.Clear();
            }
        }

        public void Flush(PrimitivesRenderer3D primitiveRend, Matrix matrix, bool clearAfterFlush = true, int maxLayer = int.MaxValue) {
            IReadOnlyList<BaseBatch> batches = primitiveRend.GetBatchesInDrawOrder();
            for (int i = 0; i < batches.Count; i++) {
                BaseBatch baseBatch = batches[i];
                if (baseBatch.Layer > maxLayer) {
                    break;
                }
                if (baseBatch.IsEmpty()) {
                    continue;
                }
                if (baseBatch is TexturedBatch3D baseTexturedBatch) {
                    Display.DepthStencilState = baseTexturedBatch.DepthStencilState;
                    Display.RasterizerState = baseTexturedBatch.RasterizerState;
                    Display.BlendState = baseTexturedBatch.BlendState;
                    if (baseTexturedBatch.UseAlphaTest) {
                        ShaderAlphaTest.Texture = baseTexturedBatch.Texture;
                        ShaderAlphaTest.SamplerState = baseTexturedBatch.SamplerState;
                        ShaderAlphaTest.Transforms.World[0] = matrix;
                        ShaderAlphaTest.AlphaThreshold = 0f;
                        ModsManager.HookAction(
                            "SetShaderParameter",
                            modLoader => {
                                modLoader.SetShaderParameter(ShaderAlphaTest, Camera);
                                return true;
                            }
                        );
                        baseTexturedBatch.FlushWithDeviceState(ShaderAlphaTest, clearAfterFlush);
                    }
                    else {
                        Shader.Texture = baseTexturedBatch.Texture;
                        Shader.SamplerState = baseTexturedBatch.SamplerState;
                        Shader.Transforms.World[0] = matrix;
                        ModsManager.HookAction(
                            "SetShaderParameter",
                            modLoader => {
                                modLoader.SetShaderParameter(Shader, Camera);
                                return true;
                            }
                        );
                        baseTexturedBatch.FlushWithDeviceState(Shader, clearAfterFlush);
                    }
                }
                else {
                    baseBatch.Flush(matrix, Vector4.One, clearAfterFlush);
                }
            }
        }
    }
}
