using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class BasicFogGoo : TextureSettingsGoo<BasicFogControls>
{
	public override string TypeName => "Mandelhopper Basic Fog";

	public override string TypeDescription => "Official Basic Fog settings.";

	public BasicFogGoo()
		: base(new BasicFogControls())
	{
	}

	public BasicFogGoo(BasicFogControls v)
		: base(v)
	{
	}

	protected override void Validate(BasicFogControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<BasicFogControls> Copy(BasicFogControls v)
	{
		return new BasicFogGoo(v);
	}

	public override string ToString()
	{
		return "Basic Fog";
	}
}
