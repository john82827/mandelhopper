using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class DepthOfFieldParameter : HiddenCameraParameter<DepthOfFieldGoo>
{
	public DepthOfFieldParameter()
		: base(new GH_InstanceDescription("Mandelhopper Depth of Field", "DOF", "Classic depth-of-field settings.", "Mandelhopper", "04 Scene & Settings"), new Guid("bc846f43-ddf8-48a4-9664-e973369787bc"))
	{
	}
}
