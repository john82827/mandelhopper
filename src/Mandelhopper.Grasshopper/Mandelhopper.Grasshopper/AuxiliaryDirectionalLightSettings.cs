using System;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class AuxiliaryDirectionalLightSettings : AuxiliaryLightComponentBase
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

	public AuxiliaryDirectionalLightSettings()
		: base("Auxiliary Directional Light Settings", "Aux Directional", "Additional official directional light with independent color and shadows.", AuxiliaryLightType.Directional, new Guid("965cdf69-e09f-4f8d-aeb4-cce1f78a2a16"))
	{
	}
}
