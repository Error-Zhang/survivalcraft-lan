using System.Xml.Linq;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class SettingsPersistenceTest
{
    [Fact]
    public void LoadsEmbeddedConfigsFromSettingsDocument()
    {
        const string key = "SettingsPersistenceTestConfig";
        string previousUserId = SettingsManager.UserId;
        ModsManager.RemoveConfigForTesting(key);

        try
        {
            SettingsPersistence.LoadSettingsElement(
                new XElement(
                    "Settings",
                    new XElement("Configs", new XAttribute(key, "loaded")),
                    new XElement(
                        "Value",
                        new XAttribute("Name", nameof(SettingsManager.UserId)),
                        new XAttribute("Type", typeof(string).FullName),
                        new XAttribute("Value", "native"))));

            Assert.True(ModsManager.Configs.TryGetValue(key, out string value));
            Assert.Equal("loaded", value);
            Assert.Equal("native", SettingsManager.UserId);
        }
        finally
        {
            ModsManager.RemoveConfigForTesting(key);
            SettingsManager.UserId = previousUserId;
        }
    }
}
