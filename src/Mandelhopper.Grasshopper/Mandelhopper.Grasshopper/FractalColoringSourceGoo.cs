using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class FractalColoringSourceGoo : CameraSettingsGoo<FractalColoringSourceControls>
{
	public override string TypeName => "Mandelhopper Coloring Source";

	public override string TypeDescription => "Official Mandelbulber fractal coloring source.";

	public FractalColoringSourceGoo()
		: base(new FractalColoringSourceControls())
	{
	}

	public FractalColoringSourceGoo(FractalColoringSourceControls v)
		: base(v)
	{
	}

	protected override void Validate(FractalColoringSourceControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<FractalColoringSourceControls> Copy(FractalColoringSourceControls v)
	{
		return new FractalColoringSourceGoo(v);
	}

	public override string ToString()
	{
		return "Fractal Coloring Source";
	}
}
