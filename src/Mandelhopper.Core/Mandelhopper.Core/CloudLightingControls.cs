using System;

namespace Mandelhopper.Core;

public sealed record CloudLightingControls(Vector4d? Color = null, double AmbientLight = 0.0, bool CastShadows = true, double ShadowStepScale = 1.0, int ShadowMaxSteps = 0)
{
	public Vector4d EffectiveColor => Color ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public void Validate()
	{
		if (!EffectiveColor.IsFinite || !double.IsFinite(AmbientLight) || AmbientLight < 0.0 || AmbientLight > 1.0 || !double.IsFinite(ShadowStepScale) || ShadowStepScale < 0.05 || ShadowStepScale > 100.0 || ShadowMaxSteps < 0 || ShadowMaxSteps > 100000)
		{
			throw new ArgumentException("Cloud shadow Step Scale must be 0.05–100; Max Steps must be 0 (render limit) or 1–100000.");
		}
	}
}
