using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class AmbientOcclusionGoo : GH_Goo<AmbientOcclusionControls>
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

	public override string TypeName => "Mandelhopper Ambient Occlusion";

	public override string TypeDescription => "Official Mandelbulber ambient occlusion settings.";

	public AmbientOcclusionGoo()
	{
		Value = new AmbientOcclusionControls();
	}

	public AmbientOcclusionGoo(AmbientOcclusionControls v)
	{
		Value = v;
	}

	public override IGH_Goo Duplicate()
	{
		return new AmbientOcclusionGoo(Value);
	}

	public override string ToString()
	{
		return "Ambient Occlusion Settings";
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
			Value = JsonSerializer.Deserialize<AmbientOcclusionControls>(r.GetString("json"));
			return (object)Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
