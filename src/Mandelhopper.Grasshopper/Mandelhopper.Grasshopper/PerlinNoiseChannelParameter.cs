using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class PerlinNoiseChannelParameter : HiddenTextureParameter<PerlinNoiseChannelGoo>
{
	public PerlinNoiseChannelParameter()
		: base(new GH_InstanceDescription("Perlin Noise Channel", "Perlin Channel", "Official Perlin material channel settings.", "Mandelhopper", "03 Surface & Light"), new Guid("7b265671-1bd9-4b18-a3de-0d352745ac61"))
	{
	}
}
