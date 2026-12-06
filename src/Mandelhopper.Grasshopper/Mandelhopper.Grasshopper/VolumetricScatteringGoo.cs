using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class VolumetricScatteringGoo : GH_Goo<VolumetricScatteringControls>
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

	public override string TypeName => "Mandelhopper Volumetric Scattering";

	public override string TypeDescription => "Official Mandelbulber 2.34 Rayleigh blue and Mie red scattering controls.";

	public VolumetricScatteringGoo()
	{
		Value = new VolumetricScatteringControls();
	}

	public VolumetricScatteringGoo(VolumetricScatteringControls value)
	{
		Value = value;
	}

	public override IGH_Goo Duplicate()
	{
		return new VolumetricScatteringGoo(Value);
	}

	public override string ToString()
	{
		return "Volumetric Scattering";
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
			Value = JsonSerializer.Deserialize<VolumetricScatteringControls>(r.GetString("json"));
			return (object)Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
