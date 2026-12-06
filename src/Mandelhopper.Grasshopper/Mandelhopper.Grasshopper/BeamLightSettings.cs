using System;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class BeamLightSettings : AuxiliaryLightComponentBase
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

	public BeamLightSettings()
		: base("Beam Light Settings", "Beam Light", "Official beam light sampling along the Position–Target segment.", AuxiliaryLightType.Beam, new Guid("0b3b10f4-6ca1-4b9a-826a-e2fd3874bf24"))
	{
	}
}
