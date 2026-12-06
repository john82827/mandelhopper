using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorIterationGoo : CameraSettingsGoo<ExtraColorIterationControls>
{
	public override string TypeName => "Mandelhopper Extra Color Iteration";

	public override string TypeDescription => "Official iteration add and multiply color controls.";

	public ExtraColorIterationGoo()
		: base(new ExtraColorIterationControls())
	{
	}

	public ExtraColorIterationGoo(ExtraColorIterationControls v)
		: base(v)
	{
	}

	protected override void Validate(ExtraColorIterationControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<ExtraColorIterationControls> Copy(ExtraColorIterationControls v)
	{
		return new ExtraColorIterationGoo(v);
	}

	public override string ToString()
	{
		return "Extra Color Iteration";
	}
}
