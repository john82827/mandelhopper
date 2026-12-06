using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class PerlinLayerGoo : TextureSettingsGoo<PerlinLayerControls>
{
	public override string TypeName => "Mandelhopper Perlin Layer";

	public override string TypeDescription => "One independent material Perlin layer.";

	public PerlinLayerGoo()
		: base(new PerlinLayerControls())
	{
	}

	public PerlinLayerGoo(PerlinLayerControls v)
		: base(v)
	{
	}

	protected override void Validate(PerlinLayerControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<PerlinLayerControls> Copy(PerlinLayerControls v)
	{
		return new PerlinLayerGoo(v);
	}

	public override string ToString()
	{
		return $"{Value.Type} Perlin";
	}
}
