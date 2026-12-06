using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ImageAdjustmentsGoo : GH_Goo<ImageAdjustmentsControls>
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

	public override string TypeName => "Mandelhopper Image Adjustments";

	public override string TypeDescription => "Official image-adjustment settings.";

	public ImageAdjustmentsGoo()
	{
		Value = new ImageAdjustmentsControls();
	}

	public ImageAdjustmentsGoo(ImageAdjustmentsControls value)
	{
		Value = value;
	}

	public override IGH_Goo Duplicate()
	{
		return new ImageAdjustmentsGoo(Value);
	}

	public override string ToString()
	{
		return "Image Adjustments";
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
			Value = JsonSerializer.Deserialize<ImageAdjustmentsControls>(r.GetString("json"));
			return (object)Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
