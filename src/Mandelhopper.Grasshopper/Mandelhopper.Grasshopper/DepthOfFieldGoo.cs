using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class DepthOfFieldGoo : CameraSettingsGoo<DepthOfFieldControls>
{
	public override string TypeName => "Mandelhopper Depth of Field";

	public override string TypeDescription => "Official classic depth-of-field settings.";

	public DepthOfFieldGoo()
		: base(new DepthOfFieldControls())
	{
	}

	public DepthOfFieldGoo(DepthOfFieldControls v)
		: base(v)
	{
	}

	protected override void Validate(DepthOfFieldControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<DepthOfFieldControls> Copy(DepthOfFieldControls v)
	{
		return new DepthOfFieldGoo(v);
	}

	public override string ToString()
	{
		return "Depth of Field";
	}
}
