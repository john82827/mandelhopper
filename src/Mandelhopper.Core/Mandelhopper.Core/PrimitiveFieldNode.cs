using System;
using System.Collections.Generic;

namespace Mandelhopper.Core;

public sealed record PrimitiveFieldNode(ScenePrimitive Primitive, bool InvertIterationFogMask = false) : FieldNode()
{
	public override void Validate(int depth = 0)
	{
		if (depth > 64)
		{
			throw new ArgumentException("Field graph exceeds the maximum depth of 64.");
		}
		Primitive.Validate();
		if (InvertIterationFogMask && !Primitive.IterationFogMask)
		{
			throw new ArgumentException("Only IFM primitives can invert an Iteration Fog mask.");
		}
	}

	internal override void Flatten(List<FieldNode> nodes)
	{
		nodes.Add(this);
	}
}
