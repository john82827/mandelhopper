using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class CloudVolumeGoo : GH_Goo<CloudVolumeControls>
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

	public override string TypeName => "Mandelhopper Cloud Volume";

	public override string TypeDescription => "Official plane/distance cloud volume placement.";

	public CloudVolumeGoo()
	{
		Value = new CloudVolumeControls();
	}

	public CloudVolumeGoo(CloudVolumeControls v)
	{
		Value = v;
	}

	public override IGH_Goo Duplicate()
	{
		return new CloudVolumeGoo(Value);
	}

	public override string ToString()
	{
		return "Cloud Volume";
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
			Value = JsonSerializer.Deserialize<CloudVolumeControls>(r.GetString("json"));
			return (object)Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
