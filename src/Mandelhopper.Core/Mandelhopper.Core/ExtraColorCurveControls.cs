using System;

namespace Mandelhopper.Core;

public sealed record ExtraColorCurveControls(bool Enabled = false, bool AddCurve = false, double AddMaximum = 1.0, double AddSpread = 1.0, double AddStart = 0.0, bool Parabola = false, double ParabolaScale = 1.0, double ParabolaStart = 0.0, bool Cosine = false, double CosinePeriod = 1.0, double CosineAdd = 1.0, double CosineStart = 0.0, bool Round = false, double RoundScale = 1.0, double Minimum = 0.0, double Maximum = 1000000.0)
{
	public void Validate()
	{
		double[] array = new double[11]
		{
			AddMaximum, AddSpread, AddStart, ParabolaScale, ParabolaStart, CosinePeriod, CosineAdd, CosineStart, RoundScale, Minimum,
			Maximum
		};
		for (int i = 0; i < array.Length; i++)
		{
			ExtraColoringValidation.Number(array[i], "Extra coloring curve value");
		}
		if (AddStart < 0.0 || ParabolaStart < 0.0 || CosineStart < 0.0)
		{
			throw new ArgumentException("Extra coloring curve start values cannot be negative.");
		}
	}
}
