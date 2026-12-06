using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class MaterialGradientGoo : CameraSettingsGoo<MaterialGradientControls>
{
	public override string TypeName => "Mandelhopper Material Gradient";

	public override string TypeDescription => "One official material gradient channel.";

	public MaterialGradientGoo()
		: base(new MaterialGradientControls())
	{
	}

	public MaterialGradientGoo(MaterialGradientControls v)
		: base(v)
	{
	}

	protected override void Validate(MaterialGradientControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<MaterialGradientControls> Copy(MaterialGradientControls v)
	{
		return new MaterialGradientGoo(v);
	}

 public override bool CastFrom(object source){if(source is GradientLayerGoo layer){Value=layer.Value.EffectiveGradient;return IsValid;}if(source is GradientLayerControls controls){Value=controls.EffectiveGradient;return IsValid;}return base.CastFrom(source);}
	public override string ToString()
	{
		return $"{Value.Channel} Gradient";
	}
}
