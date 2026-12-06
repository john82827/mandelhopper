using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class DisplacementTextureParameter : HiddenTextureParameter<DisplacementTextureGoo>
{
	public DisplacementTextureParameter()
		: base(new GH_InstanceDescription("Displacement Texture", "Displacement", "Official displacement texture settings.", "Mandelhopper", "03 Surface & Light"), new Guid("0f92bdf7-c252-4518-b7f4-f33f7001680b"))
	{
	}
}
