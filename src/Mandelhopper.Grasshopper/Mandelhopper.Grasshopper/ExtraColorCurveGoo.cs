using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorCurveGoo : CameraSettingsGoo<ExtraColorCurveControls>
{
	public override string TypeName => "Mandelhopper Extra Color Curves";

	public override string TypeDescription => "Official add, parabolic, cosine, round and clamp controls.";

	public ExtraColorCurveGoo()
		: base(new ExtraColorCurveControls())
	{
	}

	public ExtraColorCurveGoo(ExtraColorCurveControls v)
		: base(v)
	{
	}

	protected override void Validate(ExtraColorCurveControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<ExtraColorCurveControls> Copy(ExtraColorCurveControls v)
	{
		return new ExtraColorCurveGoo(v);
	}

	public override string ToString()
	{
		return "Extra Color Curves";
	}
}
