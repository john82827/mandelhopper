using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class AuxiliaryLightGoo : GH_Goo<AuxiliaryLightControls>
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

	public override string TypeName => "Mandelhopper Auxiliary Light";

	public override string TypeDescription => "One official directional, point, spot, projection, or beam light.";

	public AuxiliaryLightGoo()
	{
		Value = new AuxiliaryLightControls();
	}

	public AuxiliaryLightGoo(AuxiliaryLightControls value)
	{
		Value = value;
	}

	public override IGH_Goo Duplicate()
	{
		return new AuxiliaryLightGoo(Value);
	}

	public override string ToString()
	{
		return $"{Value.Type} Light";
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
			Value = JsonSerializer.Deserialize<AuxiliaryLightControls>(r.GetString("json"));
			return (object)Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
