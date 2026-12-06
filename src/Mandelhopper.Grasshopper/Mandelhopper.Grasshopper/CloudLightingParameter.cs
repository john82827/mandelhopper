using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class CloudLightingParameter : GH_PersistentParam<CloudLightingGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("44f09ec7-06a2-4bea-817a-837453d67ccf");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public CloudLightingParameter()
		: base(new GH_InstanceDescription("Cloud Lighting", "Cloud Lighting", "Cloud light settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref CloudLightingGoo value)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<CloudLightingGoo> values)
	{
		return GH_GetterResult.cancel;
	}
}
