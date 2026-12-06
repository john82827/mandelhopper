using System;

namespace Mandelhopper.Core;

internal static class ExtraColoringValidation
{
	public static void Number(double value, string name)
	{
		if (!double.IsFinite(value) || value < -1E+20 || value > 1E+20)
		{
			throw new ArgumentException(name + " must be finite and within the official -1e20–1e20 range.");
		}
	}
}
