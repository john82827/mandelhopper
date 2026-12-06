using System;

namespace Mandelhopper.Core;

public sealed record MetallicSpecularControls(bool Enabled = true, double Strength = 2.0, double Width = 1.0)
{
	public void Validate()
	{
		if (!double.IsFinite(Strength) || Strength < 0.0 || !double.IsFinite(Width) || Width <= 1E-10)
		{
			throw new ArgumentException("Invalid metallic specular settings.");
		}
	}
}
