using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class FractalColoringSourceParameter : HiddenCameraParameter<FractalColoringSourceGoo>
{
	public FractalColoringSourceParameter()
		: base(new GH_InstanceDescription("Mandelhopper Coloring Source", "Color Source", "Official fractal coloring source.", "Mandelhopper", "03 Surface & Light"), new Guid("883952ed-fb86-48a6-9d5b-26f9f35eb9ea"))
	{
	}
}
