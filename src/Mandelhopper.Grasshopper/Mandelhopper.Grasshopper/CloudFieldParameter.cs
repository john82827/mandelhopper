using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class CloudFieldParameter : GH_PersistentParam<CloudFieldGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("516280d4-9800-4a93-86bb-e5a61a9db6c9");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public CloudFieldParameter()
		: base(new GH_InstanceDescription("Cloud Field", "Cloud Field", "Perlin cloud density settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref CloudFieldGoo value)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<CloudFieldGoo> values)
	{
		return GH_GetterResult.cancel;
	}
}
