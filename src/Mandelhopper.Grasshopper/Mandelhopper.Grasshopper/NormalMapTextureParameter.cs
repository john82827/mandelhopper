using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class NormalMapTextureParameter : HiddenTextureParameter<NormalMapTextureGoo>
{
	public NormalMapTextureParameter()
		: base(new GH_InstanceDescription("Normal Map Texture", "Normal Map", "Official normal-map texture settings.", "Mandelhopper", "03 Surface & Light"), new Guid("dbf55a69-b4b2-4024-b2d1-c9749094c59e"))
	{
	}
}
