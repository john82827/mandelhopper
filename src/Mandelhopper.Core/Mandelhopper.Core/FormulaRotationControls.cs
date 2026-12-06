using System;

namespace Mandelhopper.Core;

public sealed record FormulaRotationControls(bool Enabled = false, bool FourDimensional = false, Vector4d AnglesA = default(Vector4d), Vector4d AnglesB = default(Vector4d), int Start = 0, int Stop = 250)
{
	public void Validate()
	{
		if (!AnglesA.IsFinite || !AnglesB.IsFinite || AnglesA.W != 0.0 || AnglesB.W != 0.0 || Start < 0 || Stop < Start)
		{
			throw new ArgumentException("Formula rotation requires finite degree angles and 0 <= Start <= Stop.");
		}
	}
}
