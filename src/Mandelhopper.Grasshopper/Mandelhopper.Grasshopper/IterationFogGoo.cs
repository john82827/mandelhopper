using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class IterationFogGoo : TextureSettingsGoo<IterationFogControls>
{
	public override string TypeName => "Mandelhopper Iteration Fog";

	public override string TypeDescription => "Official Iteration Fog settings.";

	public IterationFogGoo()
		: base(new IterationFogControls())
	{
	}

	public IterationFogGoo(IterationFogControls v)
		: base(v)
	{
	}

	protected override void Validate(IterationFogControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<IterationFogControls> Copy(IterationFogControls v)
	{
		return new IterationFogGoo(v);
	}

	public override string ToString()
	{
		return "Iteration Fog";
	}
}
