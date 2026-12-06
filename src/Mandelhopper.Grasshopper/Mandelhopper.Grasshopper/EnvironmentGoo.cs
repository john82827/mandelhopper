using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class EnvironmentGoo : GH_Goo<EnvironmentControls>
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

	public override string TypeName => "Mandelhopper Environment Mapping";

	public override string TypeDescription => "Official Mandelbulber environment-map settings.";

	public EnvironmentGoo()
	{
		Value = new EnvironmentControls();
	}

	public EnvironmentGoo(EnvironmentControls value)
	{
		Value = value;
	}

	public override IGH_Goo Duplicate()
	{
		return new EnvironmentGoo(Value);
	}

	public override string ToString()
	{
		return "Environment Mapping Settings";
	}

	public override bool Write(GH_IWriter writer)
	{
		if (!IsValid)
		{
			return false;
		}
		writer.SetInt32("schema", 1);
		writer.SetString("json", JsonSerializer.Serialize(Value));
		return true;
	}

	public override bool Read(GH_IReader reader)
	{
		if (!reader.ItemExists("schema") || reader.GetInt32("schema") != 1 || !reader.ItemExists("json"))
		{
			return false;
		}
		try
		{
			Value = JsonSerializer.Deserialize<EnvironmentControls>(reader.GetString("json"));
			return (object)Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
