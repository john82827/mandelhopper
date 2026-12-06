using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class AuxiliaryLightsParameter : HiddenTextureParameter<AuxiliaryLightsGoo>
{
	public AuxiliaryLightsParameter()
		: base(new GH_InstanceDescription("Auxiliary Lights", "Aux Lights", "Official auxiliary-light collection.", "Mandelhopper", "03 Surface & Light"), new Guid("25987c6a-f04f-4716-ad92-f1a0d4ec9af7"))
	{
	}
}
