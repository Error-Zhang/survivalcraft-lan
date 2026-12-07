using GameEntitySystem;
using TemplatesDatabase;

namespace SCIENEW;

public class ComponentCreativeGenerator : Component
{
	public float m_voltage;

	public float m_power;

	public override void Load(ValuesDictionary valuesDictionary)
	{
		base.Load(valuesDictionary);
		m_voltage = valuesDictionary.GetValue("Voltage", 1f);
		m_power = valuesDictionary.GetValue("Power", 3f);
	}

	public override void Save(ValuesDictionary valuesDictionary)
	{
		base.Save(valuesDictionary);
		valuesDictionary.SetValue("Voltage", m_voltage);
		valuesDictionary.SetValue("Power", m_power);
	}
}
