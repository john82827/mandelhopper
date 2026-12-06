using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class PerlinNoiseParameter : HiddenTextureParameter<PerlinNoiseGoo>
{
	public PerlinNoiseParameter()
		: base(new GH_InstanceDescription("Material Perlin Noise", "Perlin Noise", "Assembled official material Perlin noise settings.", "Mandelhopper", "03 Surface & Light"), new Guid("fb5fbe43-b6f5-45c2-a491-51221449c9e9"))
	{
	}
}
