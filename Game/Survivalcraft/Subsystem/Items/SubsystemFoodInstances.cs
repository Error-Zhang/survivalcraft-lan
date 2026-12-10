using Survivalcraft.Simulation.Food;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game;

[SubsystemTemplate("FoodInstances")]
public sealed class SubsystemFoodInstances : Subsystem, IUpdateable {
    private const int MaximumHandle = (1 << 18) - 1;
    private readonly Dictionary<int, FoodInstance> m_instances = [];
    private SubsystemTerrain m_subsystemTerrain;
    private int m_nextHandle = 1;

    public UpdateOrder UpdateOrder => UpdateOrder.Default;

    public bool TryGet(long value, out FoodInstance instance) {
        if (Terrain.ExtractContents(value) != GetCookedFoodBlockIndex()) {
            instance = null;
            return false;
        }
        return m_instances.TryGetValue(Terrain.ExtractData(value), out instance);
    }

    public long Add(FoodInstance instance) {
        ArgumentNullException.ThrowIfNull(instance);
        int handle = AllocateHandle();
        m_instances.Add(handle, instance);
        return Terrain.MakeBlockValue(GetCookedFoodBlockIndex(), 0, handle);
    }

    public long Add(CookingSession session) {
        ArgumentNullException.ThrowIfNull(session);
        if (session.State != CookingSessionState.Completed || session.Result == null) {
            throw new InvalidOperationException("Cooking session must be completed before creating an item.");
        }
        return Add(session.Result);
    }

    public bool Remove(long value) =>
        Terrain.ExtractContents(value) == GetCookedFoodBlockIndex()
        && m_instances.Remove(Terrain.ExtractData(value));

    public void Update(float dt) {
        if (!float.IsFinite(dt) || dt <= 0f) {
            return;
        }
        foreach (FoodInstance instance in m_instances.Values) {
            instance.AdvanceFreshness(dt / 240f);
        }
    }

    public override void Load(ValuesDictionary valuesDictionary) {
        m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
        m_instances.Clear();
        m_nextHandle = valuesDictionary.GetValue("NextHandle", 1);
        foreach ((string _, object value) in valuesDictionary.GetValue("Instances", new ValuesDictionary())) {
            if (value is not ValuesDictionary instanceValues) {
                continue;
            }
            int handle = instanceValues.GetValue<int>("Handle");
            m_instances[handle] = FoodInstance.Load(instanceValues.GetValue<ValuesDictionary>("Food"));
            m_nextHandle = Math.Max(m_nextHandle, handle + 1);
        }
    }

    public override void Save(ValuesDictionary valuesDictionary) {
        valuesDictionary.SetValue("NextHandle", m_nextHandle);
        ValuesDictionary instances = new();
        valuesDictionary.SetValue("Instances", instances);
        foreach ((int handle, FoodInstance instance) in m_instances) {
            ValuesDictionary item = new();
            item.SetValue("Handle", handle);
            ValuesDictionary food = new();
            instance.Save(food);
            item.SetValue("Food", food);
            instances.SetValue(handle.ToString(), item);
        }
    }

    private int GetCookedFoodBlockIndex() => m_subsystemTerrain.RuntimeServices.BlockRegistry.GetBlockIndex("cooked_food");

    private int AllocateHandle() {
        for (int i = 0; i < MaximumHandle; i++) {
            int handle = m_nextHandle;
            m_nextHandle = m_nextHandle >= MaximumHandle ? 1 : m_nextHandle + 1;
            if (!m_instances.ContainsKey(handle)) {
                return handle;
            }
        }
        throw new InvalidOperationException("No cooked food handles are available.");
    }
}
