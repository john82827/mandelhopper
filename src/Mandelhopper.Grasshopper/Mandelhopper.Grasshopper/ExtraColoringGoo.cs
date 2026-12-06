using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColoringGoo : CameraSettingsGoo<ExtraColoringControls>
{
	public override string TypeName => "Mandelhopper Extra Coloring";

	public override string TypeDescription => "Official Extra Coloring assembly.";

	public ExtraColoringGoo()
		: base(new ExtraColoringControls())
	{
	}

	public ExtraColoringGoo(ExtraColoringControls v)
		: base(v)
	{
	}

	protected override void Validate(ExtraColoringControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<ExtraColoringControls> Copy(ExtraColoringControls v)
	{
		return new ExtraColoringGoo(v);
	}

	public override string ToString()
	{
		return "Extra Coloring";
	}
}
