using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class VolumetricScatteringParameter : HiddenTextureParameter<VolumetricScatteringGoo>
{
	public VolumetricScatteringParameter()
		: base(new GH_InstanceDescription("Volumetric Scattering", "Scattering", "Official Rayleigh/Mie volume scattering.", "Mandelhopper", "04 Scene & Settings"), new Guid("ed37512d-a5d8-485c-ae24-9b8d7f9e067e"))
	{
	}
}
