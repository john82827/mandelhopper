using System;
using System.Linq;

namespace Mandelhopper.Core;

public sealed record IterationFogControls(bool Enabled = false, double Opacity = 1000.0, double Trim = 4.0, double TrimHigh = 250.0, double Color1MaxIterations = 8.0, double Color2MaxIterations = 12.0, Vector4d? Color1 = null, Vector4d? Color2 = null, Vector4d? Color3 = null, double BrightnessBoost = 1.0, bool CastShadows = true)
{
	public Vector4d EffectiveColor1 => Color1 ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public Vector4d EffectiveColor2 => Color2 ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public Vector4d EffectiveColor3 => Color3 ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public bool HasCollapsedColorInterval => (float)Color1MaxIterations == (float)Trim || (float)Color2MaxIterations == (float)Color1MaxIterations;

	public void Validate()
	{
		if (new double[6] { Opacity, Trim, TrimHigh, Color1MaxIterations, Color2MaxIterations, BrightnessBoost }.Any((double v) => !double.IsFinite(v) || v < 0.0) || BrightnessBoost > 1000000.0 || TrimHigh > 1000.0 || Color1MaxIterations > 1000.0 || Color2MaxIterations > 1000.0 || ((float)Color2MaxIterations == (float)Color1MaxIterations && (float)Color1MaxIterations > (float)Trim) || !EffectiveColor1.IsFinite || !EffectiveColor2.IsFinite || !EffectiveColor3.IsFinite)
		{
			throw new ArgumentException("Iteration Fog requires finite in-range settings and a defined color at positive opacity. Equal second color thresholds above Trim remain undefined in the official shader; collapsed intervals at or below Trim and reversed thresholds are supported.");
		}
	}
}
