using System;
using System.Collections.Generic;

namespace Mandelhopper.Core;

public sealed record OfficialFormulaFieldNode(OfficialFormulaParameters Formula, IterationSettings Iteration) : FieldNode()
{
	public override void Validate(int depth = 0)
	{
		if (depth > 64)
		{
			throw new ArgumentException("Field graph exceeds the maximum depth of 64.");
		}
		Formula.Validate();
		Iteration.Validate();
	}

	internal override void Flatten(List<FieldNode> nodes)
	{
		nodes.Add(this);
	}
}
