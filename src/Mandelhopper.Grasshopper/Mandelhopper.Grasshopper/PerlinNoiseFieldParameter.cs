using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class PerlinNoiseFieldParameter : HiddenTextureParameter<PerlinNoiseFieldGoo>
{
	public PerlinNoiseFieldParameter()
		: base(new GH_InstanceDescription("Perlin Noise Field", "Perlin Field", "Official material Perlin field settings.", "Mandelhopper", "03 Surface & Light"), new Guid("9bb87201-08cb-4ad5-82bc-2599197e4d02"))
	{
	}
}
