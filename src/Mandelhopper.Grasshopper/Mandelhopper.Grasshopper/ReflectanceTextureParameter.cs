using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ReflectanceTextureParameter : HiddenTextureParameter<ReflectanceTextureGoo>
{
	public ReflectanceTextureParameter()
		: base(new GH_InstanceDescription("Reflectance Texture", "Reflectance", "Official reflectance texture settings.", "Mandelhopper", "03 Surface & Light"), new Guid("6ee85edb-306d-4e9c-80df-a02413e27bce"))
	{
	}
}
