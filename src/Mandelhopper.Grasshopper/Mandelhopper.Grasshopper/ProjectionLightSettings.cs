using System;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ProjectionLightSettings : AuxiliaryLightComponentBase
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

	public ProjectionLightSettings()
		: base("Projection Light Settings", "Projection Light", "Official image projection light with custom texture Path.", AuxiliaryLightType.Projection, new Guid("0f252f02-0287-4359-bd72-acfc14a3a228"))
	{
	}
}
