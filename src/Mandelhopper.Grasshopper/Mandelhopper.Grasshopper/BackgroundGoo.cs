using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class BackgroundGoo : GH_Goo<BackgroundControls>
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

	public override string TypeName => "Mandelhopper Background";

	public override string TypeDescription => "Official environment background settings.";

	public BackgroundGoo()
	{
		Value = new BackgroundControls();
	}

	public BackgroundGoo(BackgroundControls v)
	{
		Value = v;
	}

	public override IGH_Goo Duplicate()
	{
		return new BackgroundGoo(Value);
	}

	public override string ToString()
	{
		return "Background Settings";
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
			Value = JsonSerializer.Deserialize<BackgroundControls>(r.GetString("json"));
			return (object)Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}

	public override bool CastFrom(object source)
	{
		if (source is AppearanceGoo appearanceGoo)
		{
			Value = new BackgroundControls(ThreeColors: false, appearanceGoo.Value.BackgroundColor, null, null, 1.0, 1.0, appearanceGoo.Value.BackgroundColor.W);
			return true;
		}
		return false;
	}
}
