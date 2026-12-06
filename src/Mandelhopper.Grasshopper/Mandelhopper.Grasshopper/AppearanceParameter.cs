using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class AppearanceParameter : GH_PersistentParam<AppearanceGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("92206367-fb78-4497-8495-62a1f45a7eaf");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public AppearanceParameter()
		: base(new GH_InstanceDescription("Mandelhopper Appearance", "Appearance", "Shared surface and light settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref AppearanceGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<AppearanceGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
