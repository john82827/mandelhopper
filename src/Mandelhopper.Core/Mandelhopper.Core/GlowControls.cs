using System;

namespace Mandelhopper.Core;

public sealed record GlowControls(bool Enabled = false, double Intensity = 0.2, Vector4d? Color1 = null, Vector4d? Color2 = null)
{
	public Vector4d EffectiveColor1 => Color1 ?? new Vector4d(0.6253757534142061, 0.6822766460669871, 0.7551689936675059, 1.0);

	public Vector4d EffectiveColor2 => Color2 ?? new Vector4d(0.8726939803158618, 0.9290913252460518, 0.9522850385290302, 1.0);

	public void Validate()
	{
		if (!double.IsFinite(Intensity) || Intensity < 0.0 || Intensity > 1000000000000000.0 || !EffectiveColor1.IsFinite || !EffectiveColor2.IsFinite)
		{
			throw new ArgumentException("Invalid official glow settings.");
		}
	}
}
