using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ColorLuminosityTextureGoo : TextureSettingsGoo<ColorLuminosityTextureControls>
{
	public override string TypeName => "Mandelhopper Color / Luminosity Texture";

	public override string TypeDescription => "Official color and luminosity texture settings.";

	public ColorLuminosityTextureGoo()
		: base(new ColorLuminosityTextureControls())
	{
	}

	public ColorLuminosityTextureGoo(ColorLuminosityTextureControls v)
		: base(v)
	{
	}

	protected override void Validate(ColorLuminosityTextureControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<ColorLuminosityTextureControls> Copy(ColorLuminosityTextureControls v)
	{
		return new ColorLuminosityTextureGoo(v);
	}

	public override string ToString()
	{
		return "Color / Luminosity Texture";
	}
}
