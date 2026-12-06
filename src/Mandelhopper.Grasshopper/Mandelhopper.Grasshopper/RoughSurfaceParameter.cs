using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class RoughSurfaceParameter : HiddenTextureParameter<RoughSurfaceGoo>
{
	public RoughSurfaceParameter()
		: base(new GH_InstanceDescription("Rough Surface", "Rough", "Official rough-surface settings.", "Mandelhopper", "03 Surface & Light"), new Guid("e9aca61b-987b-4271-8b51-807dfb25d860"))
	{
	}
}
