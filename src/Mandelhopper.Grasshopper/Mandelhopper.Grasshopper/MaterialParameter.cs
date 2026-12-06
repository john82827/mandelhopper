using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class MaterialParameter : GH_PersistentParam<MaterialGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("aac91a7f-7dfe-4664-984d-cdb8779d3bdd");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public MaterialParameter()
		: base(new GH_InstanceDescription("Mandelhopper Material", "Material", "Official material settings.", "Mandelhopper", "03 Surface & Light"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref MaterialGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<MaterialGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
