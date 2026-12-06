using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class DistanceFogGoo : TextureSettingsGoo<DistanceFogControls>
{
	public override string TypeName => "Mandelhopper Distance Fog";

	public override string TypeDescription => "Official Distance Volumetric Fog settings.";

	public DistanceFogGoo()
		: base(new DistanceFogControls())
	{
	}

	public DistanceFogGoo(DistanceFogControls v)
		: base(v)
	{
	}

	protected override void Validate(DistanceFogControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<DistanceFogControls> Copy(DistanceFogControls v)
	{
		return new DistanceFogGoo(v);
	}

	public override string ToString()
	{
		return "Distance Fog";
	}
}
