using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorXyzParameter : HiddenCameraParameter<ExtraColorXyzGoo>
{
	public ExtraColorXyzParameter()
		: base(new GH_InstanceDescription("Mandelhopper Extra Color XYZ", "XYZ", "XYZ bias color source.", "Mandelhopper", "03 Surface & Light"), new Guid("2a499589-4d49-42df-8075-0f9210a28b86"))
	{
	}
}
