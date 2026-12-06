using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class PlasticSpecularGoo : TextureSettingsGoo<PlasticSpecularControls>
{
	public override string TypeName => "Mandelhopper Plastic Specular";

	public override string TypeDescription => "Official plastic specular settings.";

	public PlasticSpecularGoo()
		: base(new PlasticSpecularControls())
	{
	}

	public PlasticSpecularGoo(PlasticSpecularControls v)
		: base(v)
	{
	}

	protected override void Validate(PlasticSpecularControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<PlasticSpecularControls> Copy(PlasticSpecularControls v)
	{
		return new PlasticSpecularGoo(v);
	}

	public override string ToString()
	{
		return "Plastic Specular";
	}
}
