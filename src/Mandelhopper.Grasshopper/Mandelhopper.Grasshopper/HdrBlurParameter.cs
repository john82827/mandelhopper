using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class HdrBlurParameter : GH_PersistentParam<HdrBlurGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("f35e14f9-8de6-4d2d-bbc0-13809822c7c3");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public HdrBlurParameter()
		: base(new GH_InstanceDescription("Mandelhopper HDR Blur", "HDR Blur", "Official HDR blur settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref HdrBlurGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<HdrBlurGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
