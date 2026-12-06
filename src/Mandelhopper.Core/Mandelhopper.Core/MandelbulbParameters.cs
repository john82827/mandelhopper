using System;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Mandelhopper.Core;

public sealed record MandelbulbParameters(double Power = 9.0, double AlphaDegrees = 0.0, double BetaDegrees = 0.0)
{
	[JsonIgnore]
	public double AlphaRadians => AlphaDegrees * (Math.PI / 180.0);

	[JsonIgnore]
	public double BetaRadians => BetaDegrees * (Math.PI / 180.0);

	public const int OfficialFormulaId = 2;

	public const double DefaultBailout = 10.0;

	public void Validate()
	{
		if (!double.IsFinite(Power) || !double.IsFinite(AlphaDegrees) || !double.IsFinite(BetaDegrees))
		{
			throw new ArgumentException("Formula parameters must be finite.");
		}
	}

	[CompilerGenerated]
	private MandelbulbParameters(MandelbulbParameters original)
	{
		Power = original.Power;
		AlphaDegrees = original.AlphaDegrees;
		BetaDegrees = original.BetaDegrees;
	}
}
