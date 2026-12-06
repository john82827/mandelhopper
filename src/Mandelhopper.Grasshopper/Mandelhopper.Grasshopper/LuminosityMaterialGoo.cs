using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class LuminosityMaterialGoo : TextureSettingsGoo<LuminosityMaterialControls>
{
	public override string TypeName => "Mandelhopper Luminosity Material";

	public override string TypeDescription => "Official luminosity settings.";

	public LuminosityMaterialGoo()
		: base(new LuminosityMaterialControls())
	{
	}

	public LuminosityMaterialGoo(LuminosityMaterialControls v)
		: base(v)
	{
	}

	protected override void Validate(LuminosityMaterialControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<LuminosityMaterialControls> Copy(LuminosityMaterialControls v)
	{
		return new LuminosityMaterialGoo(v);
	}

	public override string ToString()
	{
		return "Luminosity Material";
	}
}
