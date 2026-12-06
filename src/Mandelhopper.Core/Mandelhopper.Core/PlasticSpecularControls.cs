using System;

namespace Mandelhopper.Core;

public sealed record PlasticSpecularControls(bool Enabled = true, double Strength = 5.0, double Width = 0.05, Vector4d? Color = null)
{
	public Vector4d EffectiveColor => Color ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public void Validate()
	{
		if (!EffectiveColor.IsFinite || !double.IsFinite(Strength) || Strength < 0.0 || !double.IsFinite(Width) || Width <= 1E-10)
		{
			throw new ArgumentException("Invalid plastic specular settings.");
		}
	}
}
