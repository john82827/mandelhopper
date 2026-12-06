using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class DisplacementTextureGoo : TextureSettingsGoo<DisplacementTextureControls>
{
	public override string TypeName => "Mandelhopper Displacement Texture";

	public override string TypeDescription => "Official displacement texture settings.";

	public DisplacementTextureGoo()
		: base(new DisplacementTextureControls())
	{
	}

	public DisplacementTextureGoo(DisplacementTextureControls v)
		: base(v)
	{
	}

	protected override void Validate(DisplacementTextureControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<DisplacementTextureControls> Copy(DisplacementTextureControls v)
	{
		return new DisplacementTextureGoo(v);
	}

	public override string ToString()
	{
		return "Displacement Texture";
	}
}
