using System;

namespace Mandelhopper.Core;

public sealed record ImageAdjustmentsControls(double Brightness = 1.0, double Contrast = 1.0, double Gamma = 1.0, bool Hdr = false, double Saturation = 1.0)
{
	public void Validate()
	{
		if (!double.IsFinite(Brightness) || Brightness < 0.0 || Brightness > 1000000000000000.0 || !double.IsFinite(Contrast) || Contrast < 0.0 || Contrast > 1000000000000000.0 || !double.IsFinite(Gamma) || Gamma <= 0.0 || Gamma > 1000000000000000.0 || !double.IsFinite(Saturation) || Saturation < 0.0 || Saturation > 1000000000000000.0)
		{
			throw new ArgumentException("Brightness, Contrast and Saturation must be 0–1e15; Gamma must be greater than zero and at most 1e15.");
		}
	}
}
