using System;

namespace Mandelhopper.Core;

public sealed record BasicFogControls(bool Enabled = false, double Visibility = 20.0, Vector4d? Color = null, bool CastShadows = false)
{
	public Vector4d EffectiveColor => Color ?? new Vector4d(0.9063706416418708, 0.9338826581216144, 1.0, 1.0);

	public void Validate()
	{
		if (!double.IsFinite(Visibility) || Visibility <= 0.0 || Visibility > 1000000000000000.0 || !EffectiveColor.IsFinite)
		{
			throw new ArgumentException("Basic Fog visibility must be greater than zero and at most 1e15.");
		}
	}
}
