using System;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class PointLightSettings : AuxiliaryLightComponentBase
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

	public PointLightSettings()
		: base("Point Light Settings", "Point Light", "Official auxiliary point light with distance decay and shadow controls.", AuxiliaryLightType.Point, new Guid("f18964ee-0429-439b-adad-e90ccb196129"))
	{
	}
}
