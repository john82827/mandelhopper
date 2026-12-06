using System;

namespace Mandelhopper.Core;

public sealed record PerlinNoiseChannelControls(bool Enabled = false, double Intensity = 1.0, bool Invert = false)
{
	public void Validate()
	{
		if (!double.IsFinite(Intensity) || Intensity < 1E-15 || Intensity > 1000000000000000.0)
		{
			throw new ArgumentException("Invalid official Perlin noise channel settings.");
		}
	}
}
