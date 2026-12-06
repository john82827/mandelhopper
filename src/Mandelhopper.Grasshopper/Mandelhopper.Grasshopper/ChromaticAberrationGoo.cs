using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ChromaticAberrationGoo : GH_Goo<ChromaticAberrationControls>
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

	public override string TypeName => "Mandelhopper Chromatic Aberration";

	public override string TypeDescription => "Official chromatic-aberration post-filter settings.";

	public ChromaticAberrationGoo()
	{
		Value = new ChromaticAberrationControls();
	}

	public ChromaticAberrationGoo(ChromaticAberrationControls value)
	{
		Value = value;
	}

	public override IGH_Goo Duplicate()
	{
		return new ChromaticAberrationGoo(Value);
	}

	public override string ToString()
	{
		return "Chromatic Aberration";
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
			Value = JsonSerializer.Deserialize<ChromaticAberrationControls>(r.GetString("json"));
			return (object)Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
