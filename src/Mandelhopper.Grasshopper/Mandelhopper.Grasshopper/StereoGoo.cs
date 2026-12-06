using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class StereoGoo : CameraSettingsGoo<StereoControls>
{
	public override string TypeName => "Mandelhopper Stereo";

	public override string TypeDescription => "Official stereoscopic camera settings.";

	public StereoGoo()
		: base(new StereoControls())
	{
	}

	public StereoGoo(StereoControls v)
		: base(v)
	{
	}

	protected override void Validate(StereoControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<StereoControls> Copy(StereoControls v)
	{
		return new StereoGoo(v);
	}

	public override string ToString()
	{
		return "Stereo";
	}
}
