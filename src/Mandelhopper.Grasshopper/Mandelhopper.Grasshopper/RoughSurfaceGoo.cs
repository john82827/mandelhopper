using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class RoughSurfaceGoo : TextureSettingsGoo<RoughSurfaceControls>
{
	public override string TypeName => "Mandelhopper Rough Surface";

	public override string TypeDescription => "Official rough-surface settings.";

	public RoughSurfaceGoo()
		: base(new RoughSurfaceControls())
	{
	}

	public RoughSurfaceGoo(RoughSurfaceControls v)
		: base(v)
	{
	}

	protected override void Validate(RoughSurfaceControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<RoughSurfaceControls> Copy(RoughSurfaceControls v)
	{
		return new RoughSurfaceGoo(v);
	}

	public override string ToString()
	{
		return "Rough Surface";
	}
}
