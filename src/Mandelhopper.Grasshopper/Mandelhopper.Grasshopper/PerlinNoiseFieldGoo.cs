using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class PerlinNoiseFieldGoo : TextureSettingsGoo<PerlinNoiseFieldControls>
{
	public override string TypeName => "Mandelhopper Perlin Noise Field";

	public override string TypeDescription => "Official Mandelbulber material Perlin field.";

	public PerlinNoiseFieldGoo()
		: base(new PerlinNoiseFieldControls())
	{
	}

	public PerlinNoiseFieldGoo(PerlinNoiseFieldControls v)
		: base(v)
	{
	}

	protected override void Validate(PerlinNoiseFieldControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<PerlinNoiseFieldControls> Copy(PerlinNoiseFieldControls v)
	{
		return new PerlinNoiseFieldGoo(v);
	}

	public override string ToString()
	{
		if (!Value.Enabled)
		{
			return "Perlin Field (off)";
		}
		return $"Perlin Field ({Value.Octaves} octaves)";
	}
}
