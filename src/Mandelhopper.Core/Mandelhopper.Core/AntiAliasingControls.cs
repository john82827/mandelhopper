using System;

namespace Mandelhopper.Core;

public sealed record AntiAliasingControls(bool Enabled = false, int Size = 2, int OpenClDepth = 1, bool Adaptive = true)
{
	public void Validate()
	{
		int size = Size;
		bool flag = ((size < 1 || size > 10) ? true : false);
		bool flag2 = flag;
		if (!flag2)
		{
			int openClDepth = OpenClDepth;
			bool flag3 = ((openClDepth < 0 || openClDepth > 5) ? true : false);
			flag2 = flag3;
		}
		if (flag2)
		{
			throw new ArgumentException("Anti-Aliasing Size must be 1–10 and OpenCL Depth 0–5.");
		}
	}
}
