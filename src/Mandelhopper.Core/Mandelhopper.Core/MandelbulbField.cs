using System;

namespace Mandelhopper.Core;

public sealed record MandelbulbField(MandelbulbParameters Formula, IterationSettings Iteration)
{
	public SceneComposition? Scene { get; init; }

	public void Validate()
	{
		if ((object)Formula == null || (object)Iteration == null)
		{
			throw new ArgumentException("Formula and iteration settings are required.");
		}
		Formula.Validate();
		Iteration.Validate();
		Scene?.Validate();
	}
}
