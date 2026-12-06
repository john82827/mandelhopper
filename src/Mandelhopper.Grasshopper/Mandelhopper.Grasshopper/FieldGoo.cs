using System;
using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class FieldGoo : GH_Goo<FieldGraph>
{
	public override bool IsValid
	{
		get
		{
			try
			{
				Value.Validate();
				return true;
			}
			catch (ArgumentException)
			{
				return false;
			}
		}
	}

	public override string TypeName => "Mandelhopper Field";

	public override string TypeDescription => "Composable Mandelbulber field node: formula, analytic primitive, or Field-to-Field Boolean.";

	public FieldGoo()
	{
		Value = new FieldGraph(new MandelbulbFieldNode(new MandelbulbParameters(), new IterationSettings()));
	}

	public FieldGoo(FieldGraph value)
	{
		Value = value;
	}

	public override IGH_Goo Duplicate()
	{
		return new FieldGoo(Value);
	}

	public override string ToString()
	{
		FieldNode root = Value.Root;
        if(root is FieldTransformNode)return "Placed Field (scene affine transform)";
        if(root is OrbitProgramFieldNode orbit)return $"Orbit Field ({orbit.Program.Steps.Count} steps, N={orbit.Iteration.MaximumIterations}, {orbit.Distance})";
		if (!(root is PrimitiveFieldNode primitiveFieldNode))
		{
			if (!(root is BooleanFieldNode booleanFieldNode))
			{
				if (!(root is MandelbulbFieldNode mandelbulbFieldNode))
				{
					if (root is OfficialFormulaFieldNode officialFormulaFieldNode)
					{
						return $"{officialFormulaFieldNode.Formula.Kind} Field (N={officialFormulaFieldNode.Iteration.MaximumIterations})";
					}
					return "Field";
				}
				return $"Mandelbulb Field (P={mandelbulbFieldNode.Formula.Power}, N={mandelbulbFieldNode.Iteration.MaximumIterations})";
			}
			return $"Boolean Field ({booleanFieldNode.Operation})";
		}
		return $"Primitive Field ({primitiveFieldNode.Primitive.Kind})";
	}

	public override bool Write(GH_IWriter writer)
	{
		if (!IsValid)
		{
			return false;
		}
		writer.SetInt32("schema", 2);
		writer.SetString("field", JsonSerializer.Serialize(Value));
		return true;
	}

	public override bool Read(GH_IReader reader)
	{
		if (!reader.ItemExists("schema") || reader.GetInt32("schema") != 2 || !reader.ItemExists("field"))
		{
			return false;
		}
		try
		{
			FieldGraph fieldGraph = JsonSerializer.Deserialize<FieldGraph>(reader.GetString("field"));
			if ((object)fieldGraph == null)
			{
				return false;
			}
			Value = fieldGraph;
			return IsValid;
		}
		catch (JsonException)
		{
			return false;
		}
	}
}
