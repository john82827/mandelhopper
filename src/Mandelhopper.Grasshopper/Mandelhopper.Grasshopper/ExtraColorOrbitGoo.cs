using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorOrbitGoo : CameraSettingsGoo<ExtraColorOrbitControls>
{
	public override string TypeName => "Mandelhopper Extra Color Orbit";

	public override string TypeDescription => "Official orbit, auxiliary, radius and radius/DE color sources.";

	public ExtraColorOrbitGoo()
		: base(new ExtraColorOrbitControls())
	{
	}

	public ExtraColorOrbitGoo(ExtraColorOrbitControls v)
		: base(v)
	{
	}

	protected override void Validate(ExtraColorOrbitControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<ExtraColorOrbitControls> Copy(ExtraColorOrbitControls v)
	{
		return new ExtraColorOrbitGoo(v);
	}

	public override string ToString()
	{
		return "Extra Color Orbit / Radius";
	}
}
