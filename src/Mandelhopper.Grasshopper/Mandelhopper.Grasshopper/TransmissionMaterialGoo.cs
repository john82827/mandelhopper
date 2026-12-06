using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class TransmissionMaterialGoo : TextureSettingsGoo<TransmissionMaterialControls>
{
	public override string TypeName => "Mandelhopper Transmission Material";

	public override string TypeDescription => "Surface transmission, refraction and absorption.";

	public TransmissionMaterialGoo()
		: base(new TransmissionMaterialControls())
	{
	}

	public TransmissionMaterialGoo(TransmissionMaterialControls v)
		: base(v)
	{
	}

	protected override void Validate(TransmissionMaterialControls v)
	{
		v.Validate();
	}

	protected override TextureSettingsGoo<TransmissionMaterialControls> Copy(TransmissionMaterialControls v)
	{
		return new TransmissionMaterialGoo(v);
	}

	public override string ToString()
	{
		return "Transmission Material";
	}
}
