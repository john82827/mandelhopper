using System;
using System.Linq;

namespace Mandelhopper.Core;

public sealed record ColorLuminosityTextureControls(bool ColorEnabled = false, double ColorIntensity = 1.0, string ColorPath = "", bool LuminosityEnabled = false, double LuminosityIntensity = 1.0, string LuminosityPath = "")
{
	public void Validate()
	{
		if (new double[2] { ColorIntensity, LuminosityIntensity }.Any((double x) => !double.IsFinite(x) || x < 0.0 || x > 10000000000.0))
		{
			throw new ArgumentException("Invalid color/luminosity texture settings.");
		}
	}
}
