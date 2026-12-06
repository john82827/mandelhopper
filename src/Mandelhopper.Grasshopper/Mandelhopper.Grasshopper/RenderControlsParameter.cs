using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class RenderControlsParameter : GH_PersistentParam<RenderControlsGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("00eeb231-0e0d-4daf-87ee-82913b26f3c2");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public RenderControlsParameter()
		: base(new GH_InstanceDescription("Mandelhopper Ray March Settings", "March Settings", "Shared ray-march quality settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref RenderControlsGoo value)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<RenderControlsGoo> values)
	{
		return GH_GetterResult.cancel;
	}
}
