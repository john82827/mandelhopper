using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class PerlinNoiseGoo : TextureSettingsGoo<PerlinNoiseControls>
{
	public override string TypeName => "Mandelhopper Perlin Noise";

	public override string TypeDescription => "Assembled official material Perlin noise settings.";

	public PerlinNoiseGoo()
		: base(new PerlinNoiseControls())
	{
	}

	public PerlinNoiseGoo(PerlinNoiseControls v)
		: base(v)
	{
	}

	protected override void Validate(PerlinNoiseControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<PerlinNoiseControls> Copy(PerlinNoiseControls v)
	{
		return new PerlinNoiseGoo(v);
	}

	public override string ToString()
	{
		if (!Value.EffectiveField.Enabled)
		{
			return "Material Perlin Noise (off)";
		}
		return "Material Perlin Noise";
	}
}
