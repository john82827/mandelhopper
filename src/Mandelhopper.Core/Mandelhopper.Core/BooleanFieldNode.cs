using System;
using System.Collections.Generic;

namespace Mandelhopper.Core;

public sealed record BooleanFieldNode(FieldNode A, FieldNode B, CsgOperation Operation = CsgOperation.Union, bool Smooth = false, double SmoothDistance = 0.1) : FieldNode()
{
 public bool OfficialEvaluation {get;init;}
	public override void Validate(int depth = 0)
	{
		if (depth > 64)
		{
			throw new ArgumentException("Field graph exceeds the maximum depth of 64.");
		}
		if ((object)A == null || (object)B == null || !Enum.IsDefined(Operation) || !double.IsFinite(SmoothDistance) || SmoothDistance <= 0.0)
		{
			throw new ArgumentException("Boolean Field requires two valid Fields, a supported operator, and a positive smooth distance.");
		}
		A.Validate(depth + 1);
		B.Validate(depth + 1);
	}

	internal override void Flatten(List<FieldNode> nodes)
	{
		A.Flatten(nodes);
		B.Flatten(nodes);
		nodes.Add(this);
	}
}
