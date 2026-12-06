using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorCurveParameter : HiddenCameraParameter<ExtraColorCurveGoo>
{
	public ExtraColorCurveParameter()
		: base(new GH_InstanceDescription("Mandelhopper Extra Color Curves", "Curves", "Final curve and clamp controls.", "Mandelhopper", "03 Surface & Light"), new Guid("5e43de8e-b468-4e61-bb5c-3b3235d27055"))
	{
	}
}
