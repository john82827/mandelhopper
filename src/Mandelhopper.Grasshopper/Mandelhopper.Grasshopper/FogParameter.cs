using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class FogParameter : GH_PersistentParam<FogGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("e355f441-9b37-4f74-a09f-dd177f463bae");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public FogParameter()
		: base(new GH_InstanceDescription("Mandelhopper Fog", "Fog", "Official fog settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref FogGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<FogGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
