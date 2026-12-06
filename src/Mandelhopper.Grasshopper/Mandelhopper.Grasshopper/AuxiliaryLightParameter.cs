using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class AuxiliaryLightParameter : HiddenTextureParameter<AuxiliaryLightGoo>
{
	public AuxiliaryLightParameter()
		: base(new GH_InstanceDescription("Auxiliary Light", "Aux Light", "One official directional, point, spot, projection, or beam light.", "Mandelhopper", "03 Surface & Light"), new Guid("c157e31e-124f-4989-8314-c38f69098c5f"))
	{
	}
}
