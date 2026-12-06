using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class RenderEffectsParameter : GH_PersistentParam<RenderEffectsGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("7367e75b-1330-405e-a56f-6e2b711900e9");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public RenderEffectsParameter()
		: base(new GH_InstanceDescription("Mandelhopper Render Effects", "Effects", "Official image adjustment and glow settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref RenderEffectsGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<RenderEffectsGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
