using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class MaterialGradientParameter : HiddenCameraParameter<MaterialGradientGoo>
{
	public MaterialGradientParameter()
		: base(new GH_InstanceDescription("Mandelhopper Material Gradient", "Gradient", "Official material gradient channel.", "Mandelhopper", "03 Surface & Light"), new Guid("2289064a-8c64-49e8-a662-c1343af7bb40"))
	{
	}
}
