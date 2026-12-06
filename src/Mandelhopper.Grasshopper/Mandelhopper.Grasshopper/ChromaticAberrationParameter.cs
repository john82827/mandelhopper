using System;
using System.Collections.Generic;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ChromaticAberrationParameter : GH_PersistentParam<ChromaticAberrationGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
	public override Guid ComponentGuid => new Guid("0dd1a6d4-c0f0-46c1-8a17-a5a7fc21fc29");

	public override GH_Exposure Exposure => GH_Exposure.hidden;

	public ChromaticAberrationParameter()
		: base(new GH_InstanceDescription("Mandelhopper Chromatic Aberration", "Chromatic", "Official chromatic-aberration settings.", "Mandelhopper", "04 Scene & Settings"))
	{
	}

	protected override GH_GetterResult Prompt_Singular(ref ChromaticAberrationGoo v)
	{
		return GH_GetterResult.cancel;
	}

	protected override GH_GetterResult Prompt_Plural(ref List<ChromaticAberrationGoo> v)
	{
		return GH_GetterResult.cancel;
	}
}
