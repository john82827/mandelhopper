using System;

namespace Mandelhopper.Core;

public sealed record ExtraColorIterationControls(bool Enabled = false, int StartIteration = 0, bool AddEnabled = true, double AddScale = 1.0, bool MultiplyEnabled = false, double MultiplyScale = 0.0)
{
	public void Validate()
	{
		int startIteration = StartIteration;
		if ((startIteration < 0 || startIteration > 9999) ? true : false)
		{
			throw new ArgumentException("Extra coloring start iteration must be 0–9999.");
		}
		ExtraColoringValidation.Number(AddScale, "AddScale");
		ExtraColoringValidation.Number(MultiplyScale, "MultiplyScale");
	}
}
