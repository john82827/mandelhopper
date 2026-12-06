using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class IterationFogParameter : HiddenTextureParameter<IterationFogGoo>
{
	public IterationFogParameter()
		: base(new GH_InstanceDescription("Iteration Fog", "Iteration Fog", "Official Iteration Fog settings.", "Mandelhopper", "04 Scene & Settings"), new Guid("1355cf6b-75dd-445e-a9ca-f5c0c48bc5e5"))
	{
	}
}
