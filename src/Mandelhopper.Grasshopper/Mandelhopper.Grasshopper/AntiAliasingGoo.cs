using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class AntiAliasingGoo : CameraSettingsGoo<AntiAliasingControls>
{
	public override string TypeName => "Mandelhopper Anti-Aliasing";

	public override string TypeDescription => "Official OpenCL anti-aliasing settings.";

	public AntiAliasingGoo()
		: base(new AntiAliasingControls())
	{
	}

	public AntiAliasingGoo(AntiAliasingControls v)
		: base(v)
	{
	}

	protected override void Validate(AntiAliasingControls v)
	{
		v.Validate();
	}

	protected override CameraSettingsGoo<AntiAliasingControls> Copy(AntiAliasingControls v)
	{
		return new AntiAliasingGoo(v);
	}

	public override string ToString()
	{
		return "Anti-Aliasing";
	}
}
