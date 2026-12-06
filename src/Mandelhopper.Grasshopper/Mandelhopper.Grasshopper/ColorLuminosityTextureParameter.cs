using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ColorLuminosityTextureParameter : HiddenTextureParameter<ColorLuminosityTextureGoo>
{
	public ColorLuminosityTextureParameter()
		: base(new GH_InstanceDescription("Color / Luminosity Texture", "Color / Luminosity", "Official color and luminosity texture settings.", "Mandelhopper", "03 Surface & Light"), new Guid("dde35aa6-cb57-418d-8f2f-ecb24639fbcb"))
	{
	}
}
