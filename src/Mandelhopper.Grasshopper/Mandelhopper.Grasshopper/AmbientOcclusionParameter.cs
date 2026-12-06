using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class AmbientOcclusionParameter : GH_PersistentParam<AmbientOcclusionGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("9d02106d-bf88-4427-92c8-d8145666a319");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public AmbientOcclusionParameter()
		: base(new GH_InstanceDescription("Mandelhopper Ambient Occlusion", "Ambient Occlusion", "Official ambient occlusion settings.", "Mandelhopper", "03 Surface & Light"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref AmbientOcclusionGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<AmbientOcclusionGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
