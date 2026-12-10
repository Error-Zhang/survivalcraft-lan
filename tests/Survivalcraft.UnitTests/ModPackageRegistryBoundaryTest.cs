using System.Runtime.CompilerServices;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModPackageRegistryBoundaryTest
{
    [Fact]
    public void PackageRegistryExposesReadOnlyLookupView()
    {
        const string packageName = "mod.package.registry.boundary";
        ModEntity entity = (ModEntity)RuntimeHelpers.GetUninitializedObject(typeof(ModEntity));
        ModsManager.RemoveModEntity(packageName);
        try
        {
            Assert.True(ModsManager.RegisterModEntity(packageName, entity));
            Assert.True(ModsManager.TryGetModEntity(packageName, out ModEntity registered));
            Assert.Same(entity, registered);

            IDictionary<string, ModEntity> registry = Assert.IsAssignableFrom<IDictionary<string, ModEntity>>(
                ModsManager.PackageNameToModEntity);
            Assert.Throws<NotSupportedException>(() => registry.Add(packageName + ".second", entity));
        }
        finally
        {
            ModsManager.RemoveModEntity(packageName);
        }
    }
}
