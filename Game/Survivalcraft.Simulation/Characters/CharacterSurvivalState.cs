using TemplatesDatabase;

namespace Survivalcraft.Simulation.Characters;

public enum CharacterAttributeGroup {
    Aptitudes,
    Physiology,
    Needs,
    Psychology
}

public sealed record CharacterAttributeDefinition(
    string Id,
    CharacterAttributeGroup Group,
    float DefaultValue,
    float MinValue,
    float MaxValue,
    bool Hidden = true
);

public sealed class CharacterAttributeRegistry {
    private readonly Dictionary<string, CharacterAttributeDefinition> m_definitions = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, CharacterAttributeDefinition> Definitions => m_definitions;

    public void Register(CharacterAttributeDefinition definition) {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(definition.Id)) {
            throw new ArgumentException("Character attribute ID cannot be empty.", nameof(definition));
        }
        if (!float.IsFinite(definition.DefaultValue)
            || !float.IsFinite(definition.MinValue)
            || !float.IsFinite(definition.MaxValue)
            || definition.MinValue > definition.MaxValue
            || definition.DefaultValue < definition.MinValue
            || definition.DefaultValue > definition.MaxValue) {
            throw new ArgumentException("Character attribute range is invalid.", nameof(definition));
        }
        if (!m_definitions.TryAdd(definition.Id, definition)) {
            throw new InvalidOperationException($"Character attribute '{definition.Id}' is already registered.");
        }
    }

    public bool Remove(string id) => m_definitions.Remove(id);

    public bool TryGet(string id, out CharacterAttributeDefinition definition) => m_definitions.TryGetValue(id, out definition);
}

public sealed class CharacterAptitudes {
    public float Constitution { get; set; } = 5f;
    public float Strength { get; set; } = 5f;
    public float Agility { get; set; } = 5f;
    public float Immunity { get; set; } = 5f;

    public float EffectiveConstitution => Math.Clamp(Constitution, 1f, 10f);
    public float EffectiveStrength => Math.Clamp(Strength, 1f, 10f);
    public float EffectiveAgility => Math.Clamp(Agility, 1f, 10f);
    public float EffectiveImmunity => Math.Clamp(Immunity, 1f, 10f);

    internal void Save(ValuesDictionary values) {
        values.SetValue("Constitution", Constitution);
        values.SetValue("Strength", Strength);
        values.SetValue("Agility", Agility);
        values.SetValue("Immunity", Immunity);
    }

    internal void Load(ValuesDictionary values) {
        Constitution = Math.Clamp(values.GetValue("Constitution", 5f), 1f, 10f);
        Strength = Math.Clamp(values.GetValue("Strength", 5f), 1f, 10f);
        Agility = Math.Clamp(values.GetValue("Agility", 5f), 1f, 10f);
        Immunity = Math.Clamp(values.GetValue("Immunity", 5f), 1f, 10f);
    }
}

public sealed class CharacterPhysiology {
    public float Health { get; set; } = 1f;
    public float Stamina { get; set; } = 1f;
    public float Pain { get; set; }
    public float ImmuneReserve { get; set; } = 1f;

    internal void Save(ValuesDictionary values) {
        values.SetValue("Health", Health);
        values.SetValue("Stamina", Stamina);
        values.SetValue("Pain", Pain);
        values.SetValue("ImmuneReserve", ImmuneReserve);
    }

    internal void Load(ValuesDictionary values) {
        Health = Math.Clamp(values.GetValue("Health", 1f), 0f, 1f);
        Stamina = Math.Clamp(values.GetValue("Stamina", 1f), 0f, 1f);
        Pain = Math.Clamp(values.GetValue("Pain", 0f), 0f, 1f);
        ImmuneReserve = Math.Clamp(values.GetValue("ImmuneReserve", 1f), 0f, 1f);
    }
}

public sealed class CharacterNeeds {
    public float Hunger { get; set; } = 0.8f;
    public float Thirst { get; set; } = 0.8f;
    public float Salt { get; set; } = 0.7f;
    public float Temperature { get; set; } = 12f;
    public float Insomnia { get; set; }
    public float Nutrition { get; set; } = 0.5f;

    internal void Save(ValuesDictionary values) {
        values.SetValue("Hunger", Hunger);
        values.SetValue("Thirst", Thirst);
        values.SetValue("Salt", Salt);
        values.SetValue("Temperature", Temperature);
        values.SetValue("Insomnia", Insomnia);
        values.SetValue("Nutrition", Nutrition);
    }

    internal void Load(ValuesDictionary values) {
        Hunger = Math.Clamp(values.GetValue("Hunger", 0.8f), 0f, 1f);
        Thirst = Math.Clamp(values.GetValue("Thirst", 0.8f), 0f, 1f);
        Salt = Math.Clamp(values.GetValue("Salt", 0.7f), 0f, 1f);
        Temperature = Math.Clamp(values.GetValue("Temperature", 12f), 0f, 24f);
        Insomnia = Math.Clamp(values.GetValue("Insomnia", 0f), 0f, 1f);
        Nutrition = Math.Clamp(values.GetValue("Nutrition", 0.5f), 0f, 1f);
    }
}

public sealed class CharacterPsychology {
    public float Spirit { get; set; } = 0.7f;
    public float Sanity { get; set; } = 0.7f;

    internal void Save(ValuesDictionary values) {
        values.SetValue("Spirit", Spirit);
        values.SetValue("Sanity", Sanity);
    }

    internal void Load(ValuesDictionary values) {
        Spirit = Math.Clamp(values.GetValue("Spirit", 0.7f), 0f, 1f);
        Sanity = Math.Clamp(values.GetValue("Sanity", 0.7f), 0f, 1f);
    }
}

public sealed class CharacterEffectInstance {
    public CharacterEffectInstance(string id, float magnitude, float duration) {
        Id = id;
        Magnitude = Math.Clamp(magnitude, 0f, 1f);
        RemainingTime = MathF.Max(duration, 0f);
    }

    public string Id { get; }
    public float Magnitude { get; }
    public float RemainingTime { get; private set; }

    internal void Advance(float elapsedSeconds) {
        RemainingTime = MathF.Max(RemainingTime - elapsedSeconds, 0f);
    }
}

public enum CharacterInjuryKind {
    External,
    Internal
}

public sealed class CharacterInjury {
    public CharacterInjury(
        string id,
        CharacterInjuryKind kind,
        string bodyPart,
        float severity,
        float pain,
        float bleeding,
        float infection,
        bool hidden
    ) {
        Id = id;
        Kind = kind;
        BodyPart = string.IsNullOrWhiteSpace(bodyPart) ? "torso" : bodyPart;
        Severity = Math.Clamp(severity, 0f, 1f);
        Pain = Math.Clamp(pain, 0f, 1f);
        Bleeding = Math.Clamp(bleeding, 0f, 1f);
        Infection = Math.Clamp(infection, 0f, 1f);
        Hidden = hidden;
    }

    public string Id { get; }
    public CharacterInjuryKind Kind { get; }
    public string BodyPart { get; }
    public float Severity { get; private set; }
    public float Pain { get; private set; }
    public float Bleeding { get; private set; }
    public float Infection { get; private set; }
    public float HealingProgress { get; private set; }
    public bool Hidden { get; }

    public bool IsActive => Severity > 0.01f;

    public void Treat(float amount, bool treatInfection = false) {
        amount = Math.Clamp(amount, 0f, 1f);
        Bleeding = MathF.Max(Bleeding - amount, 0f);
        HealingProgress = Math.Clamp(HealingProgress + amount * 0.2f, 0f, 1f);
        if (treatInfection) {
            Infection = MathF.Max(Infection - amount, 0f);
        }
        Pain = MathF.Max(Pain - amount * 0.25f, 0f);
    }

    public float Update(float elapsedSeconds, float nutrition, float immunity, bool resting) {
        if (!IsActive || elapsedSeconds <= 0f) {
            return 0f;
        }
        float recovery = elapsedSeconds * (0.00002f + 0.00006f * nutrition + 0.00004f * immunity);
        if (resting) {
            recovery *= 2f;
        }
        HealingProgress = Math.Clamp(HealingProgress + recovery, 0f, 1f);
        Infection = Math.Clamp(Infection + elapsedSeconds * (Severity * 0.00001f - immunity * 0.000002f), 0f, 1f);
        Bleeding = MathF.Max(Bleeding - elapsedSeconds * (0.00001f + HealingProgress * 0.00002f), 0f);
        float healing = HealingProgress * 0.00004f * elapsedSeconds;
        Severity = MathF.Max(Severity - healing, 0f);
        Pain = MathF.Max(Pain - elapsedSeconds * 0.00002f, 0f);
        return Bleeding * 0.00015f * elapsedSeconds + Infection * Severity * 0.00008f * elapsedSeconds;
    }

    internal void Save(ValuesDictionary values) {
        values.SetValue("Id", Id);
        values.SetValue("Kind", Kind.ToString());
        values.SetValue("BodyPart", BodyPart);
        values.SetValue("Severity", Severity);
        values.SetValue("Pain", Pain);
        values.SetValue("Bleeding", Bleeding);
        values.SetValue("Infection", Infection);
        values.SetValue("HealingProgress", HealingProgress);
        values.SetValue("Hidden", Hidden);
    }

    internal static CharacterInjury Load(ValuesDictionary values) {
        CharacterInjury injury = new(
            values.GetValue<string>("Id"),
            Enum.Parse<CharacterInjuryKind>(values.GetValue("Kind", CharacterInjuryKind.External.ToString())),
            values.GetValue("BodyPart", "torso"),
            values.GetValue("Severity", 0f),
            values.GetValue("Pain", 0f),
            values.GetValue("Bleeding", 0f),
            values.GetValue("Infection", 0f),
            values.GetValue("Hidden", false)
        );
        injury.HealingProgress = Math.Clamp(values.GetValue("HealingProgress", 0f), 0f, 1f);
        return injury;
    }
}

public sealed class CharacterInjurySet {
    private readonly List<CharacterInjury> m_values = [];
    private int m_nextId;

    public IReadOnlyList<CharacterInjury> Values => m_values;

    public float Pain => m_values.Sum(injury => injury.Pain * injury.Severity);

    public float MovementImpairment => m_values.Sum(injury => injury.BodyPart is "leg" or "arm" ? injury.Severity * 0.25f : injury.Severity * 0.1f).Clamp(0f, 1f);

    public CharacterInjury Add(CharacterInjuryKind kind, string bodyPart, float severity, bool hidden = false) {
        float normalized = Math.Clamp(severity, 0.01f, 1f);
        CharacterInjury injury = new(
            $"injury:{m_nextId++}",
            kind,
            bodyPart,
            normalized,
            Math.Clamp(normalized * 0.65f, 0f, 1f),
            kind == CharacterInjuryKind.External ? normalized * 0.2f : normalized * 0.1f,
            kind == CharacterInjuryKind.Internal ? normalized * 0.1f : normalized * 0.02f,
            hidden
        );
        m_values.Add(injury);
        return injury;
    }

    public float Update(float elapsedSeconds, float nutrition, float immunity, bool resting) {
        float damage = 0f;
        foreach (CharacterInjury injury in m_values) {
            damage += injury.Update(elapsedSeconds, nutrition, immunity, resting);
        }
        m_values.RemoveAll(injury => !injury.IsActive);
        return damage;
    }

    public void TreatExternal(float amount) {
        foreach (CharacterInjury injury in m_values.Where(injury => injury.Kind == CharacterInjuryKind.External)) {
            injury.Treat(amount);
        }
    }

    public void TreatInternal(float amount, bool treatInfection) {
        foreach (CharacterInjury injury in m_values.Where(injury => injury.Kind == CharacterInjuryKind.Internal)) {
            injury.Treat(amount, treatInfection);
        }
    }

    public void Save(ValuesDictionary values) {
        ValuesDictionary injuries = new();
        values.SetValue("Injuries", injuries);
        values.SetValue("NextInjuryId", m_nextId);
        for (int i = 0; i < m_values.Count; i++) {
            ValuesDictionary injury = new();
            m_values[i].Save(injury);
            injuries.SetValue(i.ToString(), injury);
        }
    }

    public void Load(ValuesDictionary values) {
        m_values.Clear();
        foreach ((string _, object value) in values.GetValue("Injuries", new ValuesDictionary())) {
            if (value is ValuesDictionary injury) {
                m_values.Add(CharacterInjury.Load(injury));
            }
        }
        m_nextId = values.GetValue("NextInjuryId", m_values.Count);
    }
}

public sealed class CharacterSurvivalState {
    public CharacterAptitudes Aptitudes { get; } = new();
    public CharacterPhysiology Physiology { get; } = new();
    public CharacterNeeds Needs { get; } = new();
    public CharacterPsychology Psychology { get; } = new();
    public CharacterInjurySet Injuries { get; } = new();
    public List<CharacterEffectInstance> Effects { get; } = [];
    public Dictionary<string, float> Extensions { get; } = new(StringComparer.Ordinal);

    public float EffectiveConstitution => Math.Clamp(Aptitudes.EffectiveConstitution * (0.65f + 0.35f * Needs.Nutrition), 1f, 10f);
    public float EffectiveStrength => Math.Clamp(Aptitudes.EffectiveStrength * (0.5f + 0.5f * Needs.Hunger) * (1f - Injuries.MovementImpairment), 1f, 10f);
    public float EffectiveAgility => Math.Clamp(Aptitudes.EffectiveAgility * (0.5f + 0.5f * Needs.Thirst) * (1f - Injuries.MovementImpairment), 1f, 10f);
    public float EffectiveImmunity => Math.Clamp(Aptitudes.EffectiveImmunity * (0.5f + 0.5f * Needs.Nutrition) * (0.65f + 0.35f * Physiology.ImmuneReserve), 1f, 10f);

    public void AddEffect(string id, float magnitude, float duration) {
        if (string.IsNullOrWhiteSpace(id) || !float.IsFinite(magnitude) || !float.IsFinite(duration) || duration <= 0f) {
            return;
        }
        CharacterEffectInstance existing = Effects.FirstOrDefault(effect => effect.Id == id);
        if (existing != null) {
            Effects.Remove(existing);
            magnitude = Math.Clamp(magnitude + existing.Magnitude * 0.5f, 0f, 1f);
            duration += existing.RemainingTime * 0.5f;
        }
        Effects.Add(new CharacterEffectInstance(id, magnitude, duration));
    }

    public void UpdateEffects(float elapsedSeconds) {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0f) {
            return;
        }
        foreach (CharacterEffectInstance effect in Effects) {
            switch (effect.Id) {
                case "adrenaline":
                    Physiology.Stamina = Math.Clamp(Physiology.Stamina + elapsedSeconds * 0.0008f * effect.Magnitude, 0f, 1f);
                    Needs.Thirst = Math.Clamp(Needs.Thirst - elapsedSeconds * 0.00002f * effect.Magnitude, 0f, 1f);
                    break;
                case "stimulant":
                    Needs.Insomnia = Math.Clamp(Needs.Insomnia + elapsedSeconds * 0.00003f * effect.Magnitude, 0f, 1f);
                    break;
                case "intoxicated":
                    Psychology.Sanity = Math.Clamp(Psychology.Sanity - elapsedSeconds * 0.00002f * effect.Magnitude, 0f, 1f);
                    break;
                case "comforted":
                    Psychology.Spirit = Math.Clamp(Psychology.Spirit + elapsedSeconds * 0.00002f * effect.Magnitude, 0f, 1f);
                    break;
            }
            effect.Advance(elapsedSeconds);
        }
        Effects.RemoveAll(effect => effect.RemainingTime <= 0f);
    }

    public void Save(ValuesDictionary values) {
        ValuesDictionary aptitudes = new();
        Aptitudes.Save(aptitudes);
        values.SetValue("Aptitudes", aptitudes);
        ValuesDictionary physiology = new();
        Physiology.Save(physiology);
        values.SetValue("Physiology", physiology);
        ValuesDictionary needs = new();
        Needs.Save(needs);
        values.SetValue("Needs", needs);
        ValuesDictionary psychology = new();
        Psychology.Save(psychology);
        values.SetValue("Psychology", psychology);
        Injuries.Save(values);
        ValuesDictionary effects = new();
        for (int i = 0; i < Effects.Count; i++) {
            ValuesDictionary effect = new();
            effect.SetValue("Id", Effects[i].Id);
            effect.SetValue("Magnitude", Effects[i].Magnitude);
            effect.SetValue("RemainingTime", Effects[i].RemainingTime);
            effects.SetValue(i.ToString(), effect);
        }
        values.SetValue("Effects", effects);
        ValuesDictionary extensions = new();
        foreach ((string key, float value) in Extensions) {
            extensions.SetValue(key, value);
        }
        values.SetValue("Extensions", extensions);
    }

    public void Load(ValuesDictionary values) {
        Aptitudes.Load(values.GetValue("Aptitudes", new ValuesDictionary()));
        Physiology.Load(values.GetValue("Physiology", new ValuesDictionary()));
        Needs.Load(values.GetValue("Needs", new ValuesDictionary()));
        Psychology.Load(values.GetValue("Psychology", new ValuesDictionary()));
        Injuries.Load(values);
        Effects.Clear();
        foreach ((string _, object value) in values.GetValue("Effects", new ValuesDictionary())) {
            if (value is ValuesDictionary effect) {
                AddEffect(
                    effect.GetValue<string>("Id"),
                    effect.GetValue("Magnitude", 0f),
                    effect.GetValue("RemainingTime", 0f)
                );
            }
        }
        Extensions.Clear();
        foreach ((string key, object value) in values.GetValue("Extensions", new ValuesDictionary())) {
            if (value is float number) {
                Extensions[key] = number;
            }
        }
    }
}

file static class CharacterValueExtensions {
    public static float Clamp(this float value, float min, float max) => Math.Clamp(value, min, max);
}
