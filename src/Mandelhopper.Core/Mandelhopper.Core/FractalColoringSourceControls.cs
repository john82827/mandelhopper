using System;

namespace Mandelhopper.Core;

public sealed record FractalColoringSourceControls(FractalColoringAlgorithm Algorithm = FractalColoringAlgorithm.Standard, bool Color4D = false, double SphereRadius = 1.0, Vector4d? LineDirection = null)
{
	public Vector4d EffectiveLineDirection => LineDirection ?? new Vector4d(1.0, 0.0, 0.0);

	public void Validate()
	{
		if (!Enum.IsDefined(Algorithm) || !double.IsFinite(SphereRadius) || SphereRadius < 0.0 || !EffectiveLineDirection.IsFinite)
		{
			throw new ArgumentException("Invalid official fractal coloring source settings.");
		}
	}
}
