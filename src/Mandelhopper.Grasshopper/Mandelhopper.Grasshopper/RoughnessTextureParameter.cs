using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class RoughnessTextureParameter : HiddenTextureParameter<RoughnessTextureGoo>
{
	public RoughnessTextureParameter()
		: base(new GH_InstanceDescription("Roughness Texture", "Roughness", "Official roughness texture settings.", "Mandelhopper", "03 Surface & Light"), new Guid("4fcd61b1-f79b-44ed-909f-84864720f644"))
	{
	}
}
