using System;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class RenderControlsGoo : GH_Goo<RenderControls>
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
			catch (ArgumentException)
			{
				return false;
			}
		}
	}

	public override string TypeName => "Mandelhopper Ray March Settings";

	public override string TypeDescription => "Shared ray-march quality settings for Preview and Capture.";

	public RenderControlsGoo()
	{
		Value = new RenderControls();
	}

	public RenderControlsGoo(RenderControls value)
	{
		Value = value;
	}

	public override IGH_Goo Duplicate()
	{
		return new RenderControlsGoo(Value);
	}

	public override string ToString()
	{
		return $"Ray March Settings (steps {Value.Steps}, distance {((Value.Distance == 0.0) ? "viewport" : Value.Distance.ToString("G"))})";
	}

	public override bool Write(GH_IWriter writer)
	{
		if (!IsValid)
		{
			return false;
		}
		writer.SetInt32("schema", 3);
        if(Value.Precision is not null)writer.SetString("precision",System.Text.Json.JsonSerializer.Serialize(Value.Precision));
		writer.SetInt32("steps", Value.Steps);
		writer.SetDouble("distance", Value.Distance);
		writer.SetDouble("detail", Value.Detail);
		writer.SetDouble("de_factor", Value.DeFactor);
		writer.SetDouble("smoothness", Value.Smoothness);
		writer.SetInt32("normal_method", (int)Value.NormalMethod);
		writer.SetInt32("polynomial_distance_method", (int)Value.PolynomialDistanceMethod);
        writer.SetInt32("override_mask", Value.OverrideMask);
        if(Value.OfficialPrimaryStepJitter)writer.SetBoolean("official_primary_step_jitter",true);
		return true;
	}

	public override bool Read(GH_IReader reader)
	{
		if (!reader.ItemExists("schema") || (reader.GetInt32("schema") != 1 && reader.GetInt32("schema") != 2 && reader.GetInt32("schema") != 3) || !reader.ItemExists("steps") || !reader.ItemExists("distance") || !reader.ItemExists("detail") || !reader.ItemExists("de_factor") || !reader.ItemExists("smoothness"))
		{
			return false;
		}
		Value = new RenderControls(reader.GetInt32("steps"), reader.GetDouble("distance"), reader.GetDouble("detail"), reader.GetDouble("de_factor"), reader.GetDouble("smoothness"), reader.ItemExists("normal_method") ? ((SurfaceNormalMethod)reader.GetInt32("normal_method")) : SurfaceNormalMethod.FormulaProfile, reader.ItemExists("polynomial_distance_method") ? ((PolynomialDistanceMethod)reader.GetInt32("polynomial_distance_method")) : PolynomialDistanceMethod.OrbitJacobian, reader.ItemExists("override_mask") ? reader.GetInt32("override_mask") : RenderControls.AllOverrides){Precision=reader.ItemExists("precision")?System.Text.Json.JsonSerializer.Deserialize<RayMarchPrecisionControls>(reader.GetString("precision")):null};
        if(reader.ItemExists("official_primary_step_jitter"))
            Value=Value with{OfficialPrimaryStepJitter=reader.GetBoolean("official_primary_step_jitter")};
		return IsValid;
	}
}
