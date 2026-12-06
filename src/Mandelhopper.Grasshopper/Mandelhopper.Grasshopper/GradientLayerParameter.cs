using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class GradientLayerParameter : HiddenCameraParameter<GradientLayerGoo>
{
	public GradientLayerParameter()
		: base(new GH_InstanceDescription("Gradient Layer", "Gradient Layer", "Independent material gradient layer.", "Mandelhopper", "03 Surface & Light"), new Guid("e9f05da1-0908-4f11-a081-3cecd930f10f"))
	{
	}
}
