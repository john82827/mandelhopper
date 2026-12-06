using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class DiffusionTextureParameter : HiddenTextureParameter<DiffusionTextureGoo>
{
	public DiffusionTextureParameter()
		: base(new GH_InstanceDescription("Diffusion Texture", "Diffusion", "Official diffusion texture settings.", "Mandelhopper", "03 Surface & Light"), new Guid("c5f92595-48bf-43bf-81a0-f807958781fe"))
	{
	}
}
