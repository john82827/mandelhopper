using System;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class SpotLightSettings : AuxiliaryLightComponentBase
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

	public SpotLightSettings()
		: base("Spot Light Settings", "Spot Light", "Official auxiliary conical light with hard/soft cone and shadow controls.", AuxiliaryLightType.Spot, new Guid("f403373b-6d95-43bc-a449-b93c3a32dfe2"))
	{
	}
}
