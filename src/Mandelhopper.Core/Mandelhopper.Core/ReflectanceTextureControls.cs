using System;

namespace Mandelhopper.Core;

public sealed record ReflectanceTextureControls(bool Enabled = false, double Intensity = 1.0, string Path = "")
{
	public void Validate()
	{
		if (!double.IsFinite(Intensity) || Intensity < 0.0 || Intensity > 10000000000.0)
		{
			throw new ArgumentException("Invalid reflectance texture settings.");
		}
	}
}
