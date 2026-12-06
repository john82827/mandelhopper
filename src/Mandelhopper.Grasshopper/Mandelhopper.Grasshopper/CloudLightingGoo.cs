using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class CloudLightingGoo : GH_Goo<CloudLightingControls>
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

	public override string TypeName => "Mandelhopper Cloud Lighting";

	public override string TypeDescription => "Official cloud color, ambient lighting and shadows.";

	public CloudLightingGoo()
	{
		Value = new CloudLightingControls();
	}

	public CloudLightingGoo(CloudLightingControls v)
	{
		Value = v;
	}

	public override IGH_Goo Duplicate()
	{
		return new CloudLightingGoo(Value);
	}

	public override string ToString()
	{
		return "Cloud Lighting";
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
			Value = JsonSerializer.Deserialize<CloudLightingControls>(r.GetString("json"));
			return (object)Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
