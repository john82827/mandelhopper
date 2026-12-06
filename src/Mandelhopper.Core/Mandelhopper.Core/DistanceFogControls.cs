using System;
using System.Linq;

namespace Mandelhopper.Core;

public sealed record DistanceFogControls(bool Enabled = false, double Density = 0.5, Vector4d? Color1 = null, Vector4d? Color2 = null, Vector4d? Color3 = null, double Color1Distance = 1.0, double Color2Distance = 2.0, double DistanceFactor = 1.0, double DistanceFromSurface = 1E-15, bool CastShadows = false)
{
	public Vector4d EffectiveColor1 => Color1 ?? new Vector4d(0.45777065690089264, 0.45777065690089264, 0.45777065690089264, 1.0);

	public Vector4d EffectiveColor2 => Color2 ?? new Vector4d(0.0, 0.45777065690089264, 1.0, 1.0);

	public Vector4d EffectiveColor3 => Color3 ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public void Validate()
	{
		if (new double[5] { Density, Color1Distance, Color2Distance, DistanceFactor, DistanceFromSurface }.Any((double v) => !double.IsFinite(v) || v < 0.0 || v > 1000000000000000.0) || Color1Distance <= 0.0 || Color2Distance <= 0.0 || DistanceFactor <= 0.0 || !EffectiveColor1.IsFinite || !EffectiveColor2.IsFinite || !EffectiveColor3.IsFinite)
		{
			throw new ArgumentException("Invalid official Distance Volumetric Fog settings.");
		}
	}
}
