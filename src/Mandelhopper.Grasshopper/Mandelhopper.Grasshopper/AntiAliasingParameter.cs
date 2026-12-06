using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class AntiAliasingParameter : HiddenCameraParameter<AntiAliasingGoo>
{
	public AntiAliasingParameter()
		: base(new GH_InstanceDescription("Mandelhopper Anti-Aliasing", "AA", "OpenCL anti-aliasing settings.", "Mandelhopper", "04 Scene & Settings"), new Guid("364fba67-266d-4892-9c45-7b3f252c4a01"))
	{
	}
}
