using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class GlowParameter : GH_PersistentParam<GlowGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("b3db71d1-6dd6-4c2a-937c-679fba6c80bb");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public GlowParameter()
		: base(new GH_InstanceDescription("Mandelhopper Glow", "Glow", "Official glow settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref GlowGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<GlowGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
