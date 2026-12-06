using System;

namespace Mandelhopper.Core;

public sealed record NormalMapTextureControls(bool Enabled = false, double Height = 1.0, bool FromBumpmap = false, bool InvertGreen = false, string Path = "")
{
	public void Validate()
	{
		if (!double.IsFinite(Height) || Height < 0.0001 || Height > 10000.0)
		{
			throw new ArgumentException("Invalid normal-map texture settings.");
		}
	}
}
