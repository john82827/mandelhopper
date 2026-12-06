using System;

namespace Mandelhopper.Core;

public sealed record DepthOfFieldControls(bool Enabled = false, double Focus = 6.0, double Radius = 10.0, double MaximumRadius = 250.0, bool Hdr = false, int Passes = 1, double BlurOpacity = 4.0)
{
	public void Validate()
	{
		bool flag = !double.IsFinite(Focus) || Focus < 0.0 || Focus > 10000.0 || !double.IsFinite(Radius) || Radius < 0.0 || Radius > 200.0 || !double.IsFinite(MaximumRadius) || MaximumRadius < 2.0 || MaximumRadius > 1000.0;
		if (!flag)
		{
			int passes = Passes;
			bool flag2 = ((passes < 1 || passes > 10) ? true : false);
			flag = flag2;
		}
		if (flag || !double.IsFinite(BlurOpacity) || BlurOpacity < 0.01 || BlurOpacity > 10.0)
		{
			throw new ArgumentException("DOF Focus must be 0–10000, Radius 0–200, Maximum Radius 2–1000, Passes 1–10 and Blur Opacity 0.01–10.");
		}
	}
}
