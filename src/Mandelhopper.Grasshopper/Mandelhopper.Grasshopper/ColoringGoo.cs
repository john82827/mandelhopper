using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ColoringGoo : CameraSettingsGoo<ColoringControls>
{
	public override string TypeName => "Mandelhopper Gradient Settings";

	public override string TypeDescription => "Official fractal color source and material gradient assembly.";

	public ColoringGoo()
		: base(new ColoringControls())
	{
	}

	public ColoringGoo(ColoringControls v)
		: base(v)
	{
	}

	protected override void Validate(ColoringControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<ColoringControls> Copy(ColoringControls v)
	{
		return new ColoringGoo(v);
	}

	public override string ToString()
	{
		return "Gradient Settings";
	}
}
