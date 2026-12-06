using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColoringParameter : HiddenCameraParameter<ExtraColoringGoo>
{
	public ExtraColoringParameter()
		: base(new GH_InstanceDescription("Mandelhopper Extra Coloring", "Extra Color", "Extra Coloring assembly.", "Mandelhopper", "03 Surface & Light"), new Guid("b3a47430-2a4c-4625-a1b3-76b3d802493b"))
	{
	}
}
