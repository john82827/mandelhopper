using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class StereoParameter : HiddenCameraParameter<StereoGoo>
{
	public StereoParameter()
		: base(new GH_InstanceDescription("Mandelhopper Stereo", "Stereo", "Stereoscopic camera settings.", "Mandelhopper", "04 Scene & Settings"), new Guid("74d27b7c-b936-4bbc-bb91-59c94ac35f72"))
	{
	}
}
