using System.Linq;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class AppearanceGoo : GH_Goo<AppearanceControls>
{
	public override bool IsValid
	{
		get
		{
			try
			{
				Value.Validate();
				return true;
			}
			catch
			{
				return false;
			}
		}
	}

	public override string TypeName => "Mandelhopper Appearance";

	public override string TypeDescription => "Shared surface, light, background and fog controls.";

	public AppearanceGoo()
	{
		Value = AppearanceControls.Default;
	}

	public AppearanceGoo(AppearanceControls v)
	{
		Value = v;
	}

	public override IGH_Goo Duplicate()
	{
		return new AppearanceGoo(Value);
	}

	public override string ToString()
	{
		return "Appearance Settings";
	}

	public override bool Write(GH_IWriter w)
	{
		if (!IsValid)
		{
			return false;
		}
		w.SetInt32("schema", 2);
		AppearanceControls value = Value;
		Vector4d vector4d = value.FogColor ?? value.BackgroundColor;
		double[] array = new double[19]
		{
			value.BaseColor.X,
			value.BaseColor.Y,
			value.BaseColor.Z,
			value.BaseColor.W,
			value.BackgroundColor.X,
			value.BackgroundColor.Y,
			value.BackgroundColor.Z,
			value.BackgroundColor.W,
			value.LightDirection.X,
			value.LightDirection.Y,
			value.LightDirection.Z,
			value.Ambient,
			value.Diffuse,
			value.Specular,
			value.Shininess,
			value.FogDensity,
			vector4d.X,
			vector4d.Y,
			vector4d.Z
		};
		foreach (double item_value in array)
		{
			w.SetDouble("v", item_value);
		}
		return true;
	}

	public override bool Read(GH_IReader r)
	{
		if (!r.ItemExists("schema"))
		{
			return false;
		}
		try
		{
			int @int = r.GetInt32("schema");
			double[] array = (from i in Enumerable.Range(0, (@int == 2) ? 19 : 16)
				select r.GetDouble("v", i)).ToArray();
			Value = new AppearanceControls(new Vector4d(array[0], array[1], array[2], array[3]), new Vector4d(array[4], array[5], array[6], array[7]), new Vector4d(array[8], array[9], array[10]), array[11], array[12], array[13], array[14], array[15], (@int == 2) ? new Vector4d?(new Vector4d(array[16], array[17], array[18])) : ((Vector4d?)null));
			return IsValid;
		}
		catch
		{
			return false;
		}
	}
}
