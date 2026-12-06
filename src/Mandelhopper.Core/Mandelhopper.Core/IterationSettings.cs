using System;

namespace Mandelhopper.Core;

public sealed record IterationSettings
{
	public int MaximumIterations { get; init; } = 250;

	public double Bailout { get; init; } = 10.0;

	public bool AddConstant { get; init; } = true;

	public bool Julia { get; init; }

	public Vector4d JuliaConstant { get; init; } = new Vector4d(0.0, 0.0, 0.0);

	public Vector4d ConstantMultiplier { get; init; } = new Vector4d(1.0, 1.0, 1.0, 1.0);

	public double InitialW { get; init; }

	public void Validate()
	{
		int maximumIterations = MaximumIterations;
		if ((maximumIterations < 1 || maximumIterations > 99999) ? true : false)
		{
			throw new ArgumentOutOfRangeException("MaximumIterations");
		}
		if (!double.IsFinite(Bailout) || Bailout < 1.0 || Bailout > 1000000000000000.0)
		{
			throw new ArgumentOutOfRangeException("Bailout");
		}
		if (!JuliaConstant.IsFinite || !ConstantMultiplier.IsFinite || !double.IsFinite(InitialW))
		{
			throw new ArgumentException("Constants and the initial fourth coordinate must be finite.");
		}
	}
}
