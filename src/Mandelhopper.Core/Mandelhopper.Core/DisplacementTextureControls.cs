using System;

namespace Mandelhopper.Core;

public sealed record DisplacementTextureControls(bool Enabled = false, double Height = 0.1, string Path = "")
{
	public void Validate()
	{
		if (!double.IsFinite(Height) || Height < 1E-12 || Height > 10000.0)
		{
			throw new ArgumentException("Invalid displacement texture settings.");
		}
	}
}
