using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class ReflectionMaterialGoo : TextureSettingsGoo<ReflectionMaterialControls>
{
	public override string TypeName => "Mandelhopper Reflection Material";

	public override string TypeDescription => "Official reflectance and Fresnel settings.";

	public ReflectionMaterialGoo()
		: base(new ReflectionMaterialControls())
	{
	}

	public ReflectionMaterialGoo(ReflectionMaterialControls v)
		: base(v)
	{
	}

	protected override void Validate(ReflectionMaterialControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<ReflectionMaterialControls> Copy(ReflectionMaterialControls v)
	{
		return new ReflectionMaterialGoo(v);
	}

	public override string ToString()
	{
		return "Reflection Material";
	}
}
