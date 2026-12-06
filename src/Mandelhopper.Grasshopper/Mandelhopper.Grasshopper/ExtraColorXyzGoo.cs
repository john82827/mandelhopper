using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorXyzGoo : CameraSettingsGoo<ExtraColorXyzControls>
{
	public override string TypeName => "Mandelhopper Extra Color XYZ";

	public override string TypeDescription => "Official final-orbit XYZ color source.";

	public ExtraColorXyzGoo()
		: base(new ExtraColorXyzControls())
	{
	}

	public ExtraColorXyzGoo(ExtraColorXyzControls v)
		: base(v)
	{
	}

	protected override void Validate(ExtraColorXyzControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<ExtraColorXyzControls> Copy(ExtraColorXyzControls v)
	{
		return new ExtraColorXyzGoo(v);
	}

	public override string ToString()
	{
		return "Extra Color XYZ Bias";
	}
}
