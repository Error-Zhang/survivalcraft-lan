using GameEntitySystem;
using TemplatesDatabase;

namespace SCIENEW;

public class ComponentSuperCondenser : ComponentCondenser, ICondenserComponent
{
	public static float MinOutputPower = 0f;

	public static float MaxOutputPower = 12f;

	public override float Capacitance => 50000f;

	public new float OutputPower { get; set; }

	public override void Load(ValuesDictionary valuesDictionary)
	{
		base.Load(valuesDictionary);
		OutputPower = valuesDictionary.GetValue("OutputPower", 1f);
	}

	public override void Save(ValuesDictionary valuesDictionary)
	{
		base.Save(valuesDictionary);
		valuesDictionary.SetValue("OutputPower", OutputPower);
	}
}
