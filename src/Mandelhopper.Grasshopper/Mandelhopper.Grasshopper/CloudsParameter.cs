using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class CloudsParameter : GH_PersistentParam<CloudsGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("c31ff36c-ed7c-40a6-a11c-95e916cc8058");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public CloudsParameter()
		: base(new GH_InstanceDescription("Clouds", "Clouds", "Official volume cloud settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref CloudsGoo value)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<CloudsGoo> values)
	{
		return GH_GetterResult.cancel;
	}
}
