using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ImageAdjustmentsParameter : GH_PersistentParam<ImageAdjustmentsGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("a3c30294-9910-438a-8afc-ef94484e545f");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public ImageAdjustmentsParameter()
		: base(new GH_InstanceDescription("Mandelhopper Image Adjustments", "Image Adjustments", "Official image adjustment settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref ImageAdjustmentsGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<ImageAdjustmentsGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
