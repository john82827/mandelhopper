using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;

namespace Mandelhopper.Grasshopper;

public abstract class TextureSettingsGoo<T> : GH_Goo<T> where T : class
{
	public override bool IsValid
	{
		get
		{
			try
			{
				Validate(Value);
				return true;
			}
			catch
			{
				return false;
			}
		}
	}

	protected TextureSettingsGoo(T value)
	{
		Value = value;
	}

	protected abstract void Validate(T value);

	protected abstract TextureSettingsGoo<T> Copy(T value);

	public override IGH_Goo Duplicate()
	{
		return Copy(Value);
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
			Value = JsonSerializer.Deserialize<T>(r.GetString("json"));
			return Value != null && IsValid;
		}
		catch
		{
			return false;
		}
	}
}
