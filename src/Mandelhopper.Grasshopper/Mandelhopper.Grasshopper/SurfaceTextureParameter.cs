using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class SurfaceTextureParameter : GH_PersistentParam<SurfaceTextureGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("06b98910-b512-4a75-816f-d99f71a743d1");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public SurfaceTextureParameter()
		: base(new GH_InstanceDescription("Mandelhopper Surface Textures", "Surface Textures", "Official material texture settings.", "Mandelhopper", "03 Surface & Light"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref SurfaceTextureGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<SurfaceTextureGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
