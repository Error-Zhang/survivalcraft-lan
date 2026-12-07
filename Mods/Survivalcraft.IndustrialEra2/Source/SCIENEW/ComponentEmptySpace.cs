using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace SCIENEW;

public class ComponentEmptySpace : Component
{
	public Point3 m_root;

	public override void Load(ValuesDictionary valuesDictionary)
	{
		base.Load(valuesDictionary);
		m_root = valuesDictionary.GetValue("Root", Point3.Zero);
	}

	public override void Save(ValuesDictionary valuesDictionary)
	{
		base.Save(valuesDictionary);
		valuesDictionary.SetValue("Root", m_root);
	}
}
