using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class PerlinLayerParameter : HiddenTextureParameter<PerlinLayerGoo>
{
	public PerlinLayerParameter()
		: base(new GH_InstanceDescription("Perlin Layer", "Perlin Layer", "Independent material Perlin layer.", "Mandelhopper", "03 Surface & Light"), new Guid("3b0b3491-c374-4c25-a8dd-8955fbb62bcb"))
	{
	}
}
