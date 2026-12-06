using System;

namespace Mandelhopper.Core;

public sealed record CloudVolumeControls(bool PlaneShape = false, double Height = 1.0, Vector4d? Center = null, Vector4d? RotationDegrees = null, bool DistanceMode = false, double Distance = 1.0, double DistanceLayer = 0.5, double DetailAccuracy = 1.0, double DEApproaching = 1.0, double DEMultiplier = 1.0)
{
	public Vector4d EffectiveCenter => Center ?? new Vector4d(0.0, 0.0, 0.0);

	public Vector4d EffectiveRotationDegrees => RotationDegrees ?? new Vector4d(0.0, 0.0, 0.0);

	public void Validate()
	{
		if (!double.IsFinite(Height) || Height <= 0.0 || Height > 1000000000000000.0 || !EffectiveCenter.IsFinite || EffectiveCenter.W != 0.0 || !EffectiveRotationDegrees.IsFinite || EffectiveRotationDegrees.W != 0.0 || Math.Abs(EffectiveRotationDegrees.X) > 1000000000.0 || Math.Abs(EffectiveRotationDegrees.Y) > 1000000000.0 || Math.Abs(EffectiveRotationDegrees.Z) > 1000000000.0 || !double.IsFinite(Distance) || Distance < 0.0 || Distance > 1000000000000000.0 || !double.IsFinite(DistanceLayer) || DistanceLayer <= 0.0 || DistanceLayer > 1000000000000000.0 || !double.IsFinite(DetailAccuracy) || DetailAccuracy <= 0.0 || DetailAccuracy > 1000000000000000.0 || !double.IsFinite(DEApproaching) || DEApproaching < 0.0 || DEApproaching > 1000000000000000.0 || !double.IsFinite(DEMultiplier) || DEMultiplier < 0.0 || DEMultiplier > 1000000000000000.0)
		{
			throw new ArgumentException("Invalid official Cloud Volume settings.");
		}
	}
}
