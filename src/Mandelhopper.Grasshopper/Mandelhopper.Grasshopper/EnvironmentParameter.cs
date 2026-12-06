using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class EnvironmentParameter : GH_PersistentParam<EnvironmentGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("1b64ad78-9b75-4aa3-a713-f72326e15d1e");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public EnvironmentParameter()
		: base(new GH_InstanceDescription("Mandelhopper Environment Mapping", "Environment", "Official Mandelbulber environment-map settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref EnvironmentGoo value)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<EnvironmentGoo> values)
	{
		return GH_GetterResult.cancel;
	}
}
