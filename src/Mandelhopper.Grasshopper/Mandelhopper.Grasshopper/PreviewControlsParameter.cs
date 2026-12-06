using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class PreviewControlsParameter : GH_PersistentParam<PreviewControlsGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("9beaa177-51aa-4169-98d0-51e9b71b07d2");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public PreviewControlsParameter()
		: base(new GH_InstanceDescription("Mandelhopper Preview Settings", "Preview Settings", "Viewport interaction settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref PreviewControlsGoo value)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<PreviewControlsGoo> values)
	{
		return GH_GetterResult.cancel;
	}
}
