using Survivalcraft.Simulation.Characters;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class CharacterSurvivalStateTest {
    [Fact]
    public void CoreStateRoundTripPreservesAttributesNeedsAndPsychology() {
        CharacterSurvivalState source = new();
        source.Aptitudes.Strength = 8f;
        source.Needs.Nutrition = 0.35f;
        source.Needs.Salt = 0.9f;
        source.Needs.Insomnia = 0.45f;
        source.Psychology.Spirit = 0.25f;
        source.Psychology.Sanity = 0.4f;
        source.Extensions["test:focus"] = 0.7f;
        ValuesDictionary values = new();

        source.Save(values);
        CharacterSurvivalState restored = new();
        restored.Load(values);

        Assert.Equal(8f, restored.Aptitudes.Strength);
        Assert.Equal(0.35f, restored.Needs.Nutrition);
        Assert.Equal(0.9f, restored.Needs.Salt);
        Assert.Equal(0.45f, restored.Needs.Insomnia);
        Assert.Equal(0.25f, restored.Psychology.Spirit);
        Assert.Equal(0.4f, restored.Psychology.Sanity);
        Assert.Equal(0.7f, restored.Extensions["test:focus"]);
    }

    [Fact]
    public void InjurySetSeparatesExternalAndInternalTreatment() {
        CharacterInjurySet injuries = new();
        CharacterInjury external = injuries.Add(CharacterInjuryKind.External, "arm", 0.8f);
        CharacterInjury internalInjury = injuries.Add(CharacterInjuryKind.Internal, "torso", 0.7f, hidden: true);

        injuries.TreatExternal(0.8f);
        Assert.True(external.Pain < internalInjury.Pain);
        Assert.True(internalInjury.Hidden);
        Assert.Equal(2, injuries.Values.Count);
    }

    [Fact]
    public void EffectiveAptitudesRespondToSurvivalNeedsAndInjuries() {
        CharacterSurvivalState state = new();
        float healthyStrength = state.EffectiveStrength;
        state.Needs.Hunger = 0.2f;
        state.Injuries.Add(CharacterInjuryKind.External, "leg", 0.8f);

        Assert.True(state.EffectiveStrength < healthyStrength);
        Assert.True(state.EffectiveAgility < state.Aptitudes.Agility);
    }
}
