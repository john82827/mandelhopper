using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class BasicFogParameter : HiddenTextureParameter<BasicFogGoo>
{
	public BasicFogParameter()
		: base(new GH_InstanceDescription("Basic Fog", "Basic Fog", "Official Basic Fog settings.", "Mandelhopper", "04 Scene & Settings"), new Guid("505a0979-00c4-460f-b3d2-e1a304eb7ceb"))
	{
	}
}
