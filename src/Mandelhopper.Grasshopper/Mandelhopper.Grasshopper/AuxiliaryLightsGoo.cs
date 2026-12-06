using System.Linq;
using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class AuxiliaryLightsGoo : GH_Goo<AuxiliaryLightingControls>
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

	public override string TypeName => "Mandelhopper Auxiliary Lights";

	public override string TypeDescription => "Collection of official auxiliary lights.";

	public AuxiliaryLightsGoo()
	{
		Value = new AuxiliaryLightingControls();
	}

	public AuxiliaryLightsGoo(AuxiliaryLightingControls value)
	{
		Value = value;
	}

	public override IGH_Goo Duplicate()
	{
		return new AuxiliaryLightsGoo(new AuxiliaryLightingControls(Value.Lights.ToArray()){RandomDistribution=Value.RandomDistribution});
	}

	public override string ToString()
	{
		return $"Auxiliary Lights ({Value.Lights.Length})";
	}

	public override bool Write(GH_IWriter w)
	{
		if (!IsValid)
		{
			return false;
		}
		w.SetInt32("schema", 1);
		w.SetString("json", JsonSerializer.Serialize(Value));
		return true;
	}

	public override bool Read(GH_IReader r)
	{
		if (!r.ItemExists("schema") || r.GetInt32("schema") != 1 || !r.ItemExists("json"))
		{
			return false;
		}
		try
		{
			Value = JsonSerializer.Deserialize<AuxiliaryLightingControls>(r.GetString("json"));
			return Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
