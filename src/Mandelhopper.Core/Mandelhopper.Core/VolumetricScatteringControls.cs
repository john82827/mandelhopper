using System;
using System.Linq;

namespace Mandelhopper.Core;

public sealed record VolumetricScatteringControls(double Blue = 0.0, double Red = 0.0)
{
	public void Validate()
	{
		if (new double[2] { Blue, Red }.Any((double x) => !double.IsFinite(x) || x < 0.0 || x > 1000000000000000.0))
		{
			throw new ArgumentException("Official Rayleigh/Mie scattering amounts must be between 0 and 1e15.");
		}
	}
}
