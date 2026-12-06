using System.Reflection;
using Engine.Input;
using Game;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class GamepadInputTest {
    [Theory]
    [InlineData(0.5f, 0.6f, 0.4f)]
    [InlineData(0.3f, 0.4f, 0.2f)]
    public void HitUsesTheConfiguredTriggerThresholdForHoldAndRelease(float threshold, float held, float released) {
        const string mappingName = "Hit";
        const GamePadTrigger trigger = GamePadTrigger.Right;
        const int triggerIndex = (int)trigger;
        Array states = (Array)typeof(GamePad).GetField("m_states", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        object state = states.GetValue(0)!;
        Type stateType = state.GetType();
        FieldInfo connectedField = stateType.GetField("IsConnected")!;
        FieldInfo modifierField = stateType.GetField("ModifierKeyOfCurrentCombo")!;
        float[] triggers = (float[])stateType.GetField("Triggers")!.GetValue(state)!;
        float[] lastTriggers = (float[])stateType.GetField("LastTriggers")!.GetValue(state)!;

        object priorConnected = connectedField.GetValue(state);
        object priorModifier = modifierField.GetValue(state);
        float priorTrigger = triggers[triggerIndex];
        float priorLastTrigger = lastTriggers[triggerIndex];
        float priorThreshold = SettingsManager.GamepadTriggerThreshold;
        ValuesDictionary priorMappings = SettingsManager.GamepadMappingSettings;
        try {
            SettingsManager.GamepadMappingSettings = new ValuesDictionary { { mappingName, trigger } };
            SettingsManager.GamepadTriggerThreshold = threshold;
            connectedField.SetValue(state, true);
            modifierField.SetValue(state, null);
            WidgetInput input = new(WidgetInputDevice.GamePad1);

            lastTriggers[triggerIndex] = released;
            triggers[triggerIndex] = held;
            Assert.True(input.IsGamepadDown(mappingName));
            Assert.False(input.IsGamepadDownOnce(mappingName));

            lastTriggers[triggerIndex] = held;
            triggers[triggerIndex] = released;
            Assert.False(input.IsGamepadDown(mappingName));
            Assert.True(input.IsGamepadDownOnce(mappingName));

            modifierField.SetValue(state, trigger);
            Assert.False(input.IsGamepadDownOnce(mappingName));
            modifierField.SetValue(state, null);
            lastTriggers[triggerIndex] = released;
            Assert.False(input.IsGamepadDownOnce(mappingName));
        }
        finally {
            SettingsManager.GamepadMappingSettings = priorMappings;
            SettingsManager.GamepadTriggerThreshold = priorThreshold;
            connectedField.SetValue(state, priorConnected);
            modifierField.SetValue(state, priorModifier);
            triggers[triggerIndex] = priorTrigger;
            lastTriggers[triggerIndex] = priorLastTrigger;
        }
    }
}
