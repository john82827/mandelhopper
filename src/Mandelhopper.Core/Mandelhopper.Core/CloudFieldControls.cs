using System;

namespace Mandelhopper.Core;

public sealed record CloudFieldControls(bool Enabled = false, int Octaves = 5, int Seed = 12345, double Opacity = 10.0, double Density = 0.25, double Period = 1.0, Vector4d? Speed = null, int Frame = 0, bool SharpEdges = false, double Sharpness = 100.0)
{
	public Vector4d EffectiveSpeed => Speed ?? new Vector4d(0.0, 0.0, 0.0);

	public void Validate()
	{
		int octaves = Octaves;
		bool flag = ((octaves < 1 || octaves > 150) ? true : false);
		bool flag2 = flag;
		if (!flag2)
		{
			int seed = Seed;
			bool flag3 = ((seed < 0 || seed > 1000000) ? true : false);
			flag2 = flag3;
		}
		if (flag2 || !double.IsFinite(Opacity) || Opacity < 0.0 || Opacity > 1000000000000000.0 || !double.IsFinite(Density) || Density < 0.0 || Density > 1.0 || !double.IsFinite(Period) || Period <= 1E-15 || Period > 1000000000000000.0 || !EffectiveSpeed.IsFinite || EffectiveSpeed.W != 0.0 || Frame < 0 || Frame > 1000000 || !double.IsFinite(Sharpness) || Sharpness < 1.0 || Sharpness > 1000000000000000.0)
		{
			throw new ArgumentException("Invalid official Cloud Field settings.");
		}
	}
}
