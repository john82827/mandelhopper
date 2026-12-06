using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class PerlinNoiseChannelGoo : TextureSettingsGoo<PerlinNoiseChannelControls>
{
	public override string TypeName => "Mandelhopper Perlin Noise Channel";

	public override string TypeDescription => "Official Perlin material channel modulation.";

	public PerlinNoiseChannelGoo()
		: base(new PerlinNoiseChannelControls())
	{
	}

	public PerlinNoiseChannelGoo(PerlinNoiseChannelControls v)
		: base(v)
	{
	}

	protected override void Validate(PerlinNoiseChannelControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<PerlinNoiseChannelControls> Copy(PerlinNoiseChannelControls v)
	{
		return new PerlinNoiseChannelGoo(v);
	}

	public override string ToString()
	{
		if (!Value.Enabled)
		{
			return "Perlin Channel (off)";
		}
		return $"Perlin Channel ({Value.Intensity:g4})";
	}
}
