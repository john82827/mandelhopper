using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class TransmissionMaterialParameter : HiddenTextureParameter<TransmissionMaterialGoo>
{
	public TransmissionMaterialParameter()
		: base(new GH_InstanceDescription("Transmission Material", "Transmission", "Transmission settings.", "Mandelhopper", "03 Surface & Light"), new Guid("2986994b-a2a5-4016-adaa-318db1d47544"))
	{
	}
}
