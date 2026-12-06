using System;
using System.Linq;

namespace Mandelhopper.Core;

public static class FieldGraphAdapter
{
	public static FieldGraph FromLegacy(MandelbulbField value)
	{
		value.Validate();
		FieldNode fieldNode = new MandelbulbFieldNode(value.Formula, value.Iteration);
		PrimitiveFieldNode[] iterationFogMasks = Array.Empty<PrimitiveFieldNode>();
		SceneComposition scene = value.Scene;
		if ((object)scene != null)
		{
			scene.Validate();
			iterationFogMasks = (from p in scene.Primitives
				where p.Enabled && p.IterationFogMask
				select new PrimitiveFieldNode(p)).ToArray();
			ScenePrimitive[] array = scene.Primitives.Where((ScenePrimitive p) => p.Enabled && !p.IterationFogMask).ToArray();
			if (scene.PrimitiveOnly && array.Length != 0)
			{
				fieldNode = new PrimitiveFieldNode(array[0]);
			}
			for (int num = (scene.PrimitiveOnly ? 1 : 0); num < array.Length; num++)
			{
				ScenePrimitive scenePrimitive = array[num];
				fieldNode = new BooleanFieldNode(fieldNode, new PrimitiveFieldNode(scenePrimitive), scenePrimitive.Operation, scenePrimitive.SmoothDeCombineEnabled, scenePrimitive.SmoothDeCombineDistance);
			}
		}
		return new FieldGraph(fieldNode, iterationFogMasks, (object)value.Scene != null, new MandelbulbFieldNode(value.Formula, value.Iteration));
	}
}
