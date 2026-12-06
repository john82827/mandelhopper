using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class RoughnessTextureGoo : TextureSettingsGoo<RoughnessTextureControls>
{
	public override string TypeName => "Mandelhopper Roughness Texture";

	public override string TypeDescription => "Official roughness texture settings.";

	public RoughnessTextureGoo()
		: base(new RoughnessTextureControls())
	{
	}

	public RoughnessTextureGoo(RoughnessTextureControls v)
		: base(v)
	{
	}

	protected override void Validate(RoughnessTextureControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<RoughnessTextureControls> Copy(RoughnessTextureControls v)
	{
		return new RoughnessTextureGoo(v);
	}

	public override string ToString()
	{
		return "Roughness Texture";
	}
}
