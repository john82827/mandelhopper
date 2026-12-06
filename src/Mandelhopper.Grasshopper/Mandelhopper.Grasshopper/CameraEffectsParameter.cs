using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class CameraEffectsParameter : HiddenCameraParameter<CameraEffectsGoo>
{
	public CameraEffectsParameter()
		: base(new GH_InstanceDescription("Mandelhopper Camera Effects", "Camera FX", "AA, DOF and stereo settings.", "Mandelhopper", "04 Scene & Settings"), new Guid("c8044669-aac2-4d11-87bb-b62ac7ee0d41"))
	{
	}
}
