using System;

namespace Mandelhopper.Core;

public sealed record HdrBlurControls(bool Enabled = false, double Radius = 10.0, double Intensity = 0.1)
{
	public void Validate()
	{
		if (!double.IsFinite(Radius) || Radius < 0.0001 || Radius > 1000.0 || !double.IsFinite(Intensity) || Intensity < 0.0 || Intensity > 1000.0)
		{
			throw new ArgumentException("HDR Blur Radius must be 0.0001–1000 and Intensity 0–1000.");
		}
	}
}
