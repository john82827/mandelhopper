using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class LightingParameter : GH_PersistentParam<LightingGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("81b9289c-4a76-42e9-8ec6-b264e74ce039");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public LightingParameter()
		: base(new GH_InstanceDescription("Mandelhopper Lighting", "Lighting", "Official light settings.", "Mandelhopper", "03 Surface & Light"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref LightingGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<LightingGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
