using System;

namespace Mandelhopper.Core;

public sealed record PerlinNoiseFieldControls(bool Enabled = false, int Seed = 12345, int Octaves = 5, Vector4d? Period = null, Vector4d? PositionOffset = null, Vector4d? RotationDegrees = null, double ValueOffset = 0.0, bool Absolute = false)
{
	public Vector4d EffectivePeriod => Period ?? new Vector4d(1.0, 1.0, 1.0);

	public Vector4d EffectivePositionOffset => PositionOffset ?? new Vector4d(0.0, 0.0, 0.0);

	public Vector4d EffectiveRotationDegrees => RotationDegrees ?? new Vector4d(0.0, 0.0, 0.0);

	public void Validate()
	{
		int seed = Seed;
		bool flag = ((seed < 0 || seed > 1000000) ? true : false);
		bool flag2 = flag;
		if (!flag2)
		{
			int octaves = Octaves;
			bool flag3 = ((octaves < 1 || octaves > 100) ? true : false);
			flag2 = flag3;
		}
		bool flag4 = flag2 || !EffectivePeriod.IsFinite || EffectivePeriod.W != 0.0 || Math.Abs(EffectivePeriod.X) < 1E-15 || Math.Abs(EffectivePeriod.Y) < 1E-15 || Math.Abs(EffectivePeriod.Z) < 1E-15 || !EffectivePositionOffset.IsFinite || EffectivePositionOffset.W != 0.0 || !EffectiveRotationDegrees.IsFinite || EffectiveRotationDegrees.W != 0.0 || !double.IsFinite(ValueOffset);
		if (!flag4)
		{
			double valueOffset = ValueOffset;
			bool flag3 = ((valueOffset < -1.0 || valueOffset > 1.0) ? true : false);
			flag4 = flag3;
		}
		if (flag4)
		{
			throw new ArgumentException("Invalid official Perlin noise field settings.");
		}
	}
}
