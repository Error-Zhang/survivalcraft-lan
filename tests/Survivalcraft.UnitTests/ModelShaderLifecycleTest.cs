using System.Runtime.CompilerServices;
using Engine.Graphics;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class ModelShaderLifecycleTest {
    [Fact]
    public void ClosingOneProjectUnregistersOnlyItsOwnedShaders() {
        using Project firstProject = new();
        using Project secondProject = new();
        SubsystemModelsRenderer first = new();
        SubsystemModelsRenderer second = new();
        firstProject.RegisterSubsystem(first);
        secondProject.RegisterSubsystem(second);
        List<ModelShader> firstOwned = [];
        List<ModelShader> secondOwned = [];
        first.InitializeDefaultShaders((_, _, _) => CreateTracked(firstOwned), 64);
        second.InitializeDefaultShaders((_, _, _) => CreateTracked(secondOwned), 64);
        using ModelShader borrowed = CreateTracked();
        first.ShaderOpaque = borrowed;
        first.ShaderAlphaTested = borrowed;

        firstProject.Dispose();

        Assert.Equal(4, firstOwned.Count);
        Assert.All(firstOwned, shader => {
            Assert.True(shader.m_isDisposed);
            Assert.DoesNotContain(shader, GraphicsResource.RegisteredResources);
        });
        Assert.All(secondOwned, shader => {
            Assert.False(shader.m_isDisposed);
            Assert.Contains(shader, GraphicsResource.RegisteredResources);
        });
        Assert.Null(second.ShaderOpaque);
        Assert.Null(first.ShaderOpaque);
        Assert.False(borrowed.m_isDisposed);
        Assert.Contains(borrowed, GraphicsResource.RegisteredResources);
    }

    [Fact]
    public void AFailedShaderStartupReleasesCompletedProgramsAndCanBeRetried() {
        using SubsystemModelsRenderer renderer = new() { MaxInstancesCount = 36 };
        List<ModelShader> partial = [];
        InvalidOperationException startupError = new("模拟第三个着色器创建失败。");
        Assert.Same(startupError, Assert.Throws<InvalidOperationException>(() => renderer.InitializeDefaultShaders(
            (_, _, _) => partial.Count == 2 ? throw startupError : CreateTracked(partial), 48)));
        Assert.All(partial, shader => Assert.DoesNotContain(shader, GraphicsResource.RegisteredResources));

        List<(bool AlphaTested, int Instances, int Joints)> variants = [];
        List<ModelShader> retried = [];
        renderer.InitializeDefaultShaders((alphaTested, instances, joints) => {
            variants.Add((alphaTested, instances, joints));
            return CreateTracked(retried);
        }, 48);

        Assert.Equal([(false, 36, 0), (true, 36, 0), (false, 1, 48), (true, 1, 48)], variants);
        renderer.Dispose();
        renderer.Dispose();
        Assert.All(retried, shader => Assert.DoesNotContain(shader, GraphicsResource.RegisteredResources));
    }

    [Fact]
    public void AReleaseFailureDoesNotLeaveTheOtherWorldShadersRegistered() {
        using SubsystemModelsRenderer renderer = new();
        List<ModelShader> owned = [];
        InvalidOperationException releaseError = new("模拟着色器删除失败。");
        renderer.InitializeDefaultShaders((alphaTested, _, joints) => {
            if (alphaTested && joints > 0) {
                FailingReleaseShader failing = (FailingReleaseShader)RuntimeHelpers.GetUninitializedObject(typeof(FailingReleaseShader));
                failing.Failure = releaseError;
                GraphicsResource.Register(failing);
                owned.Add(failing);
                return failing;
            }
            return CreateTracked(owned);
        }, 48);

        Assert.Same(releaseError, Assert.Throws<InvalidOperationException>(renderer.Dispose));
        Assert.All(owned, shader => Assert.DoesNotContain(shader, GraphicsResource.RegisteredResources));
    }

    static ModelShader CreateTracked(List<ModelShader> destination = null) {
        ModelShader shader = (ModelShader)RuntimeHelpers.GetUninitializedObject(typeof(ModelShader));
        GraphicsResource.Register(shader);
        destination?.Add(shader);
        return shader;
    }

    sealed class FailingReleaseShader : ModelShader {
        public Exception Failure { get; set; }

        public FailingReleaseShader() : base(string.Empty, string.Empty, false, 1, 0) { }

        public override void Dispose() {
            base.Dispose();
            throw Failure;
        }
    }
}
