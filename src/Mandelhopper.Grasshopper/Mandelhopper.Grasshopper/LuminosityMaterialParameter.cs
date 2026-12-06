using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class LuminosityMaterialParameter : HiddenTextureParameter<LuminosityMaterialGoo>
{
	public LuminosityMaterialParameter()
		: base(new GH_InstanceDescription("Luminosity Material", "Luminosity", "Official luminosity settings.", "Mandelhopper", "03 Surface & Light"), new Guid("6d065dc7-72da-45ed-8871-d7ab1d074c1a"))
	{
	}
}
