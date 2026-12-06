using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorInitialGoo : CameraSettingsGoo<ExtraColorInitialControls>
{
	public override string TypeName => "Mandelhopper Extra Color Initial";

	public override string TypeDescription => "Official initial-value and initial-condition color sources.";

	public ExtraColorInitialGoo()
		: base(new ExtraColorInitialControls())
	{
	}

	public ExtraColorInitialGoo(ExtraColorInitialControls v)
		: base(v)
	{
	}

	protected override void Validate(ExtraColorInitialControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<ExtraColorInitialControls> Copy(ExtraColorInitialControls v)
	{
		return new ExtraColorInitialGoo(v);
	}

	public override string ToString()
	{
		return "Extra Color Initial";
	}
}
