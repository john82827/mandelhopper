using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ColoringParameter : HiddenCameraParameter<ColoringGoo>
{
	public ColoringParameter()
		: base(new GH_InstanceDescription("Mandelhopper Gradient Settings", "Gradient Settings", "Fractal color source and material gradients.", "Mandelhopper", "03 Surface & Light"), new Guid("78a4e187-8d5c-49ad-b1de-f0d2b1fc4458"))
	{
	}
}
