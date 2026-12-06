using System;

namespace Mandelhopper.Core;

public sealed record ChromaticAberrationControls(bool Enabled = false, double Radius = 5.0, double Intensity = 5.0, bool Reverse = false)
{
	public void Validate()
	{
		if (!double.IsFinite(Radius) || Radius < 0.0 || Radius > 1000.0 || !double.IsFinite(Intensity) || Intensity < 0.0 || Intensity > 1000.0)
		{
			throw new ArgumentException("Chromatic Aberration Radius and Intensity must be 0–1000.");
		}
	}
}
