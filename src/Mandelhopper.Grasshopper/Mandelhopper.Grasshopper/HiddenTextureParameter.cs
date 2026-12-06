using System;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;

namespace Mandelhopper.Grasshopper;

public abstract class HiddenTextureParameter<TGoo>(GH_InstanceDescription description, Guid guid) : GH_PersistentParam<TGoo>(description) where TGoo : class, IGH_Goo, new()
{
	protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;

	public override Guid ComponentGuid => guid;

	public override GH_Exposure Exposure => GH_Exposure.hidden;



	protected override GH_GetterResult Prompt_Singular(ref TGoo value)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<TGoo> values)
	{
		return GH_GetterResult.cancel;
	}
}
