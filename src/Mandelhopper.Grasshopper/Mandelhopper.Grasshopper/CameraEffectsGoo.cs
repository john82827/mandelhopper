using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class CameraEffectsGoo : CameraSettingsGoo<CameraEffectsControls>
{
	public override string TypeName => "Mandelhopper Camera Effects";

	public override string TypeDescription => "Typed AA, DOF and stereo assembly.";

	public CameraEffectsGoo()
		: base(new CameraEffectsControls())
	{
	}

	public CameraEffectsGoo(CameraEffectsControls v)
		: base(v)
	{
	}

	protected override void Validate(CameraEffectsControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<CameraEffectsControls> Copy(CameraEffectsControls v)
	{
		return new CameraEffectsGoo(v);
	}

	public override string ToString()
	{
		return "Camera Effects";
	}
}
