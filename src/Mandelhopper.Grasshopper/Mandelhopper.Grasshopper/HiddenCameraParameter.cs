using System;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;

namespace Mandelhopper.Grasshopper;

public abstract class HiddenCameraParameter<TGoo>(GH_InstanceDescription d, Guid id) : GH_PersistentParam<TGoo>(d) where TGoo : class, IGH_Goo, new()
{
	protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;

	public override Guid ComponentGuid => id;

	public override GH_Exposure Exposure => GH_Exposure.hidden;



	protected override GH_GetterResult Prompt_Singular(ref TGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<TGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
