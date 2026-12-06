using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class TextureLayerGoo : TextureSettingsGoo<TextureLayerControls>
{
	public override string TypeName => "Mandelhopper Texture Layer";

	public override string TypeDescription => "One independently mapped material texture layer.";

	public TextureLayerGoo()
		: base(new TextureLayerControls())
	{
	}

	public TextureLayerGoo(TextureLayerControls v)
		: base(v)
	{
	}

	protected override void Validate(TextureLayerControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<TextureLayerControls> Copy(TextureLayerControls v)
	{
		return new TextureLayerGoo(v);
	}

	public override string ToString()
	{
		return $"{Value.Type} Texture";
	}
}
