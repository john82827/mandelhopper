using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ReflectanceTextureGoo : TextureSettingsGoo<ReflectanceTextureControls>
{
	public override string TypeName => "Mandelhopper Reflectance Texture";

	public override string TypeDescription => "Official reflectance texture settings.";

	public ReflectanceTextureGoo()
		: base(new ReflectanceTextureControls())
	{
	}

	public ReflectanceTextureGoo(ReflectanceTextureControls v)
		: base(v)
	{
	}

	protected override void Validate(ReflectanceTextureControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<ReflectanceTextureControls> Copy(ReflectanceTextureControls v)
	{
		return new ReflectanceTextureGoo(v);
	}

	public override string ToString()
	{
		return "Reflectance Texture";
	}
}
