using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class SurfaceMaterialGoo : TextureSettingsGoo<SurfaceMaterialControls>
{
	public override string TypeName => "Mandelhopper Surface Material";

	public override string TypeDescription => "Official surface color and shading.";

	public SurfaceMaterialGoo()
		: base(new SurfaceMaterialControls())
	{
	}

	public SurfaceMaterialGoo(SurfaceMaterialControls v)
		: base(v)
	{
	}

	protected override void Validate(SurfaceMaterialControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<SurfaceMaterialControls> Copy(SurfaceMaterialControls v)
	{
		return new SurfaceMaterialGoo(v);
	}

	public override string ToString()
	{
		return "Surface Material";
	}
}
