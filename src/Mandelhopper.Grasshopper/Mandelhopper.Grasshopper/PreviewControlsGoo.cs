using System;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class PreviewControlsGoo : GH_Goo<PreviewControls>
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

	public override string TypeName => "Mandelhopper Preview Settings";

	public override string TypeDescription => "Dynamic viewport resolution, timing and OpenCL dispatch settings.";

	public PreviewControlsGoo()
	{
		Value = new PreviewControls();
	}

	public PreviewControlsGoo(PreviewControls value)
	{
		Value = value;
	}

	public override IGH_Goo Duplicate()
	{
		return new PreviewControlsGoo(Value);
	}

	public override string ToString()
	{
		return $"Preview Settings ({Value.DynamicRatio:G}x, {Value.TargetFps} FPS, {Value.TileRows} rows, MC max {(Value.MaximumPrimarySamples==0?"source":Value.MaximumPrimarySamples.ToString())})";
	}

	public override bool Write(GH_IWriter writer)
	{
		if (!IsValid)
		{
			return false;
		}
		writer.SetInt32("schema", 2);
		writer.SetDouble("dynamic_ratio", Value.DynamicRatio);
		writer.SetInt32("target_fps", Value.TargetFps);
		writer.SetInt32("settle_ms", Value.SettleMilliseconds);
		writer.SetInt32("dynamic_steps", Value.DynamicSteps);
		writer.SetInt32("dynamic_iterations", Value.DynamicIterations);
		writer.SetInt32("tile_rows", Value.TileRows);
		writer.SetInt32("dynamic_beam_samples", Value.DynamicBeamSamples);
		writer.SetBoolean("dynamic_orbit_jacobian", Value.DynamicOrbitJacobian);
		writer.SetBoolean("dynamic_fast_delta", Value.DynamicFastDelta);
		writer.SetInt32("newton_tile_rows", Value.NewtonTileRows);
		writer.SetInt32("dynamic_tree_iterations", Value.DynamicTreeIterations);
		writer.SetInt32("dynamic_tree_passes", Value.DynamicTreePasses);
		writer.SetInt32("jos_tile_rows", Value.JosTileRows);
        writer.SetBoolean("depth_composition", Value.DepthComposition);
        writer.SetInt32("primary_mc_maximum",Value.MaximumPrimarySamples);
        writer.SetInt32("moving_display",Value.MovingDisplay);
		return true;
	}

	public override bool Read(GH_IReader reader)
	{
		if (!reader.ItemExists("schema") || (reader.GetInt32("schema") != 1 && reader.GetInt32("schema") != 2) || !reader.ItemExists("dynamic_ratio") || !reader.ItemExists("target_fps") || !reader.ItemExists("settle_ms") || !reader.ItemExists("dynamic_steps") || !reader.ItemExists("dynamic_iterations") || !reader.ItemExists("tile_rows"))
		{
			return false;
		}
		Value = new PreviewControls(reader.GetDouble("dynamic_ratio"), reader.GetInt32("target_fps"), reader.GetInt32("settle_ms"), reader.GetInt32("dynamic_steps"), reader.GetInt32("dynamic_iterations"), reader.GetInt32("tile_rows"), (!reader.ItemExists("dynamic_beam_samples")) ? 1 : reader.GetInt32("dynamic_beam_samples"), reader.ItemExists("dynamic_orbit_jacobian") && reader.GetBoolean("dynamic_orbit_jacobian"), reader.ItemExists("dynamic_fast_delta") && reader.GetBoolean("dynamic_fast_delta"), reader.ItemExists("newton_tile_rows") ? reader.GetInt32("newton_tile_rows") : 16, reader.ItemExists("dynamic_tree_iterations") ? reader.GetInt32("dynamic_tree_iterations") : 1, reader.ItemExists("dynamic_tree_passes") ? reader.GetInt32("dynamic_tree_passes") : 4, reader.ItemExists("jos_tile_rows") ? reader.GetInt32("jos_tile_rows") : 16, reader.ItemExists("depth_composition") && reader.GetBoolean("depth_composition")){MaximumPrimarySamples=reader.ItemExists("primary_mc_maximum")?reader.GetInt32("primary_mc_maximum"):1,MovingDisplay=reader.ItemExists("moving_display")?reader.GetInt32("moving_display"):0};
		return IsValid;
	}
}
