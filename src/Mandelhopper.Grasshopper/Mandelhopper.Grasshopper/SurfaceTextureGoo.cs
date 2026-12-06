using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class SurfaceTextureGoo : GH_Goo<SurfaceTextureControls>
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

	public override string TypeName => "Mandelhopper Surface Textures";

	public override string TypeDescription => "Official color and luminosity texture settings.";

	public SurfaceTextureGoo()
	{
		Value = new SurfaceTextureControls();
	}

	public SurfaceTextureGoo(SurfaceTextureControls value)
	{
		Value = value;
	}

	public override IGH_Goo Duplicate()
	{
		return new SurfaceTextureGoo(Value);
	}

	public override string ToString()
	{
		return "Surface Texture Settings";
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
			Value = JsonSerializer.Deserialize<SurfaceTextureControls>(r.GetString("json"));
			return (object)Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
