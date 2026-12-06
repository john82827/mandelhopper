using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class NormalMapTextureGoo : TextureSettingsGoo<NormalMapTextureControls>
{
	public override string TypeName => "Mandelhopper Normal Map Texture";

	public override string TypeDescription => "Official normal-map texture settings.";

	public NormalMapTextureGoo()
		: base(new NormalMapTextureControls())
	{
	}

	public NormalMapTextureGoo(NormalMapTextureControls v)
		: base(v)
	{
	}

	protected override void Validate(NormalMapTextureControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<NormalMapTextureControls> Copy(NormalMapTextureControls v)
	{
		return new NormalMapTextureGoo(v);
	}

	public override string ToString()
	{
		return "Normal Map Texture";
	}
}
