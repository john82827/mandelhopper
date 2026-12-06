using System;

namespace Mandelhopper.Core;

public sealed record ExtraColorXyzControls(bool Enabled = false, Vector4d? AxisWeights = null, bool Signed = false, bool Divide1e13 = false, bool SquareX = false, bool SquareY = false, bool SquareZ = false, double IterationScale = 0.0)
{
	public Vector4d EffectiveAxisWeights => AxisWeights ?? new Vector4d(1.0, 1.0, 1.0);

	public void Validate()
	{
		if (!EffectiveAxisWeights.IsFinite)
		{
			throw new ArgumentException("XYZ bias weights must be finite.");
		}
		ExtraColoringValidation.Number(IterationScale, "IterationScale");
	}
}
