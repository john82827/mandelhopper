using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class BackgroundParameter : GH_PersistentParam<BackgroundGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("9849e15a-3145-459b-98ca-b06730fe3788");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public BackgroundParameter()
		: base(new GH_InstanceDescription("Mandelhopper Background", "Background", "Official environment background settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref BackgroundGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<BackgroundGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
