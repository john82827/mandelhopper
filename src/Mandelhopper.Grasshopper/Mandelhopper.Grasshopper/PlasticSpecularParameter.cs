using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class PlasticSpecularParameter : HiddenTextureParameter<PlasticSpecularGoo>
{
	public PlasticSpecularParameter()
		: base(new GH_InstanceDescription("Plastic Specular", "Plastic", "Official plastic specular settings.", "Mandelhopper", "03 Surface & Light"), new Guid("09e78903-b416-4e28-b987-25fc2c9fe591"))
	{
	}
}
