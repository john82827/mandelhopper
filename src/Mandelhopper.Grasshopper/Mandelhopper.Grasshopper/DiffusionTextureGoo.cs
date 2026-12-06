using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class DiffusionTextureGoo : TextureSettingsGoo<DiffusionTextureControls>
{
	public override string TypeName => "Mandelhopper Diffusion Texture";

	public override string TypeDescription => "Official diffusion texture settings.";

	public DiffusionTextureGoo()
		: base(new DiffusionTextureControls())
	{
	}

	public DiffusionTextureGoo(DiffusionTextureControls v)
		: base(v)
	{
	}

	protected override void Validate(DiffusionTextureControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<DiffusionTextureControls> Copy(DiffusionTextureControls v)
	{
		return new DiffusionTextureGoo(v);
	}

	public override string ToString()
	{
		return "Diffusion Texture";
	}
}
