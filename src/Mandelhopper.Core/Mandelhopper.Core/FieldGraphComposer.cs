using System;
using System.Linq;

namespace Mandelhopper.Core;

public static class FieldGraphComposer
{
 public static FieldGraph OfficialBoolean(FieldGraph a,FieldGraph b,CsgOperation operation,bool smooth=false,double smoothDistance=.1){var graph=Boolean(a,b,operation,smooth,smoothDistance);var result=graph with{Root=((BooleanFieldNode)graph.Root) with{OfficialEvaluation=true}};result.Validate();return result;}

	public static FieldGraph Boolean(FieldGraph a, FieldGraph b, CsgOperation operation, bool smooth = false, double smoothDistance = 0.1)
	{
		a.Validate();
		b.Validate();
		PrimitiveFieldNode[] array = CollectMasks(a);
		PrimitiveFieldNode[] array2 = CollectMasks(b);
		FieldNode root = a.Root;
		PrimitiveFieldNode maskA = root as PrimitiveFieldNode;
		if ((object)maskA != null)
		{
			ScenePrimitive primitive = maskA.Primitive;
			if ((object)primitive != null && primitive.IterationFogMask)
			{
				array = array.Select(delegate(PrimitiveFieldNode mask)
				{
					if (mask.Primitive == maskA.Primitive)
					{
						CsgOperation csgOperation = operation;
						bool invertIterationFogMask = false; _ = csgOperation; // 0.3.77-beta.12：原版只保留 primitive 內的 iteration fog，不再有反向遮罩
						return mask with { InvertIterationFogMask = invertIterationFogMask };
					}
					return mask;
				}).ToArray();
			}
		}
		root = b.Root;
		PrimitiveFieldNode maskB = root as PrimitiveFieldNode;
		if ((object)maskB != null)
		{
			ScenePrimitive primitive = maskB.Primitive;
			if ((object)primitive != null && primitive.IterationFogMask)
			{
				array2 = array2.Select(delegate(PrimitiveFieldNode mask)
				{
					if (mask.Primitive == maskB.Primitive)
					{
						CsgOperation csgOperation = operation;
						bool invertIterationFogMask = false; _ = csgOperation;
						return mask with { InvertIterationFogMask = invertIterationFogMask };
					}
					return mask;
				}).ToArray();
			}
		}
		PrimitiveFieldNode[] iterationFogMasks = array.Concat(array2).DistinctBy((PrimitiveFieldNode mask) => mask.Primitive).ToArray();
		FieldGraph fieldGraph = new FieldGraph(new BooleanFieldNode(a.Root, b.Root, operation, smooth, smoothDistance), iterationFogMasks, a.PreserveLegacyIterationMetadata || b.PreserveLegacyIterationMetadata || (a.HasFormula()||b.HasFormula())&&a.Root.PostOrder().Concat(b.Root.PostOrder()).OfType<PrimitiveFieldNode>().Any(p=>p.Primitive.OfficialSurfaceColoring), a.LegacyMetadataSource ?? b.LegacyMetadataSource);
		fieldGraph.Validate();
		return fieldGraph;
	}

	private static PrimitiveFieldNode[] CollectMasks(FieldGraph field)
	{
		return (field.IterationFogMasks ?? Array.Empty<PrimitiveFieldNode>()).Concat(from p in field.Root.PostOrder().OfType<PrimitiveFieldNode>()
			where p.Primitive.IterationFogMask
			select p).DistinctBy((PrimitiveFieldNode mask) => mask.Primitive).ToArray();
	}
}
