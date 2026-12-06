using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorOrbitParameter : HiddenCameraParameter<ExtraColorOrbitGoo>
{
	public ExtraColorOrbitParameter()
		: base(new GH_InstanceDescription("Mandelhopper Extra Color Orbit", "Orbit", "Orbit and radius color sources.", "Mandelhopper", "03 Surface & Light"), new Guid("87d69ba1-f2e2-4f6d-bb33-0ca1c7f6662c"))
	{
	}
}
