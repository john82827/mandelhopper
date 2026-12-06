using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class FieldParameter : GH_PersistentParam<FieldGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("4323ad7b-a6d9-453e-9a93-7c413a0e91cb");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public FieldParameter()
		: base(new GH_InstanceDescription("Mandelhopper Field", "Field", "Fractal field.", "Mandelhopper", "02 Sequence"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref FieldGoo value)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<FieldGoo> values)
	{
		return GH_GetterResult.cancel;
	}
}
