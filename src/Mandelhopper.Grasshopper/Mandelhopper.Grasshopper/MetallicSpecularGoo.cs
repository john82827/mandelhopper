using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class MetallicSpecularGoo : TextureSettingsGoo<MetallicSpecularControls>
{
	public override string TypeName => "Mandelhopper Metallic Specular";

	public override string TypeDescription => "Official metallic specular settings.";

	public MetallicSpecularGoo()
		: base(new MetallicSpecularControls())
	{
	}

	public MetallicSpecularGoo(MetallicSpecularControls v)
		: base(v)
	{
	}

	protected override void Validate(MetallicSpecularControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<MetallicSpecularControls> Copy(MetallicSpecularControls v)
	{
		return new MetallicSpecularGoo(v);
	}

	public override string ToString()
	{
		return "Metallic Specular";
	}
}
