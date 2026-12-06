using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class CloudVolumeParameter : GH_PersistentParam<CloudVolumeGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("74073c36-d5b3-4f0a-a5fd-7105c8e2ec22");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public CloudVolumeParameter()
		: base(new GH_InstanceDescription("Cloud Volume", "Cloud Volume", "Cloud spatial placement settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref CloudVolumeGoo value)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<CloudVolumeGoo> values)
	{
		return GH_GetterResult.cancel;
	}
}
