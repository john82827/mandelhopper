using System;

namespace Mandelhopper.Core;

public sealed record StereoControls(bool Enabled = false, double EyeDistance = 0.1, StereoMode Mode = StereoMode.LeftRight, bool SwapEyes = false, double InfiniteCorrection = 0.0, bool UseViewportSplit = false)
{
 public bool OfficialRays {get;init;}
	public void Validate()
	{
		if (!double.IsFinite(EyeDistance) || EyeDistance < 1E-15 || EyeDistance > 1000000000000000.0 || !Enum.IsDefined(Mode) || !double.IsFinite(InfiniteCorrection) || InfiniteCorrection < 0.0 || InfiniteCorrection > 10.0)
		{
			throw new ArgumentException("Stereo Eye Distance must be 1e-15–1e15, Mode valid, and Infinite Correction 0–10.");
		}
	}
}
