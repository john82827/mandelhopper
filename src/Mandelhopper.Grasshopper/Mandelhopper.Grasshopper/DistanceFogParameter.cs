using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class DistanceFogParameter : HiddenTextureParameter<DistanceFogGoo>
{
	public DistanceFogParameter()
		: base(new GH_InstanceDescription("Distance Fog", "Distance Fog", "Official Distance Fog settings.", "Mandelhopper", "04 Scene & Settings"), new Guid("92f7a957-25fa-449e-b99b-ced21725f7c7"))
	{
	}
}
