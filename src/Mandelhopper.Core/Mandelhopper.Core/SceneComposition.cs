using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Mandelhopper.Core;

public sealed record SceneComposition(IReadOnlyList<ScenePrimitive> Primitives)
{
	public bool PrimitiveOnly { get; init; }

	public const int MaximumPrimitives = 64;

	public void Validate()
	{
		if (Primitives == null || Primitives.Count > 64)
		{
			throw new ArgumentException($"A scene supports at most {64} primitives.");
		}
		foreach (ScenePrimitive primitive in Primitives)
		{
			primitive.Validate();
		}
		if (PrimitiveOnly && (Primitives.FirstOrDefault((ScenePrimitive primitive) => primitive.Enabled && !primitive.IterationFogMask) ?? throw new ArgumentException("Primitive Only requires at least one enabled display primitive.")).Operation != CsgOperation.Union)
		{
			throw new ArgumentException("Primitive Only requires the first enabled display primitive to use OR; there is no fractal distance for AND/SUB to combine with.");
		}
	}

	public double Evaluate(double fractalDistance, Vector4d point, double detailSize = 1E-06, bool normalCalculationMode = false)
	{
		Validate();
		if (!double.IsFinite(fractalDistance) || !point.IsFinite || !double.IsFinite(detailSize) || detailSize <= 0.0)
		{
			throw new ArgumentException("Distance, point, and detail size must be finite; detail size must be positive.");
		}
		double num = (PrimitiveOnly ? 10000000000.0 : fractalDistance);
		foreach (ScenePrimitive primitive in Primitives)
		{
			if (!primitive.Enabled || primitive.IterationFogMask)
			{
				continue;
			}
			double num2 = primitive.PrimitiveDistance(point);
			switch (primitive.Operation)
			{
			case CsgOperation.Union:
				num = (primitive.SmoothDeCombineEnabled ? SmoothUnion(num, num2, primitive.SmoothDeCombineDistance) : Math.Min(num, num2));
				break;
			case CsgOperation.Intersection:
				num = Math.Max(num, num2);
				break;
			case CsgOperation.Subtraction:
				if (num < detailSize)
				{
					num = ((!(num2 < detailSize * 1.5)) ? Math.Max(detailSize * 1.5 - num2, num) : (normalCalculationMode ? Math.Max(detailSize * 1.5 - num2, num) : (detailSize * 1.5)));
					if (num < 0.0)
					{
						num = 0.0;
					}
				}
				break;
			case CsgOperation.ReverseSubtraction:
				if (num2 < detailSize)
				{
					if (num < detailSize * 1.5)
					{
						num = (normalCalculationMode ? Math.Max(detailSize * 1.5 - num, num2) : (detailSize * 1.5));
						break;
					}
					num = Math.Max(detailSize * 1.5 - num, num2);
					if (num < 0.0)
					{
						num = 0.0;
					}
				}
				else
				{
					num = num2;
				}
				break;
			}
		}
		return num;
	}

	private static double SmoothUnion(double d1, double d2, double k)
	{
		double num = Math.Clamp(0.5 + 0.5 * (d2 - d1) / k, 0.0, 1.0);
		return d2 + (d1 - d2) * num - k * num * (1.0 - num);
	}

	[CompilerGenerated]
	private SceneComposition(SceneComposition original)
	{
		Primitives = original.Primitives;
		PrimitiveOnly = original.PrimitiveOnly;
	}
}
