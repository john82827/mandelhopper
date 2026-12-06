using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class GradientLayerGoo : CameraSettingsGoo<GradientLayerControls>
{
	public override string TypeName => "Mandelhopper Gradient Layer";

	public override string TypeDescription => "One independently sourced material gradient layer.";

	public GradientLayerGoo()
		: base(new GradientLayerControls())
	{
	}

	public GradientLayerGoo(GradientLayerControls v)
		: base(v)
	{
	}

	protected override void Validate(GradientLayerControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<GradientLayerControls> Copy(GradientLayerControls v)
	{
		return new GradientLayerGoo(v);
	}

	public override string ToString()
	{
		return $"{Value.Type} Gradient";
	}
}
