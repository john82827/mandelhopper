using System;

namespace Mandelhopper.Core;

public sealed record ExtraColorInitialControls(double InitialValue = 0.0, bool InitialCondition = false, bool Radius = false, double RadiusWeight = 1.0, bool Xyz = false, bool SignedXyz = false, Vector4d? XyzWeights = null, bool Enabled = false)
{
	public Vector4d EffectiveXyzWeights => XyzWeights ?? new Vector4d(1.0, 1.0, 1.0);

	public void Validate()
	{
		ExtraColoringValidation.Number(InitialValue, "InitialValue");
		ExtraColoringValidation.Number(RadiusWeight, "RadiusWeight");
		if (!EffectiveXyzWeights.IsFinite)
		{
			throw new ArgumentException("Initial-condition XYZ weights must be finite.");
		}
	}
}
