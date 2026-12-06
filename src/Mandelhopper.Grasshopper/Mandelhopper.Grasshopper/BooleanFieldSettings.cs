using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class BooleanFieldSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quinary;
	private static readonly (string Name, int Value)[] Operations = new(string, int)[4]
	{
		("AND", 0),
		("OR", 1),
		("SUB", 2),
		("RevSUB", 3)
	};

	public override Guid ComponentGuid => new Guid("53df53bd-9393-4b1e-bf30-0aa2611e7312");// 0.3.77-beta.12：一律用原版 Boolean 規則，沒有 OE 開關

	public BooleanFieldSettings()
		: base("Boolean Field", "Boolean", "Combine two Field inputs; either side may itself be a formula, primitive, or nested Boolean Field.", "Mandelhopper", global::Mandelhopper.Orbit.Grasshopper.RibbonCategories.Field)
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddParameter(new FieldParameter(), "Field A", "A", "First input Field.", GH_ParamAccess.item);
		p.AddParameter(new FieldParameter(), "Field B", "B", "Second input Field.", GH_ParamAccess.item);
		p.AddIntegerParameter("Operator", "OP", "Official Boolean operation; connect a Value List.", GH_ParamAccess.item, 1);
		p.AddBooleanParameter("Smooth", "SM", "Enable official smooth OR combine.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Smooth Distance", "SD", "Smooth OR blend distance.", GH_ParamAccess.item, 0.1);
        p.AddIntegerParameter("Official Iterations","N","Official N of a Boolean-mode scene (global iteration count, separate from each formula's own iterations). 0 keeps it automatic (not written). Official kernel path only; no effect on the Mandelhopper engine.",GH_ParamAccess.item,0);p[p.ParamCount-1].Optional=true;
	}


	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new FieldParameter(), "Field", "F", "Combined Field graph.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		FieldGoo destination = new FieldGoo();
		FieldGoo destination2 = new FieldGoo();
		int destination3 = 1;
		bool destination4 = false;
		double destination5 = 0.1;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3) || !da.GetData(3, ref destination4) || !da.GetData(4, ref destination5))
		{
			return;
		}
		try
		{
			EnumValueListBinder.Populate(base.Params.Input[2], Operations);
			if ((destination3 < 0 || destination3 > 3) ? true : false)
			{
				throw new ArgumentException("Operator must use one of the provided official Value List values.");
			}
			CsgOperation csgOperation = (CsgOperation)destination3;
			if (csgOperation switch
			{
				CsgOperation.ReverseSubtraction => destination.Value.Root, 
				CsgOperation.Subtraction => destination2.Value.Root, 
				_ => null, 
			} is PrimitiveFieldNode primitiveFieldNode)
			{
				PrimitiveKind kind = primitiveFieldNode.Primitive.Kind;
				if ((uint)(kind - 5) <= 1u)
				{
					AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, $"{primitiveFieldNode.Primitive.Kind} is an official zero-thickness surface; SUB cannot produce a volume cut. Use Box or Cylinder for a solid cutter.");
				}
				else if (primitiveFieldNode.Primitive.Empty && primitiveFieldNode.Primitive.WallThickness == 0.0)
				{
					AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Empty with zero Wall Thickness is a zero-thickness shell; SUB cannot produce a volume cut.");
				}
			}
			bool official=true;int officialIterations=0;da.GetData(5,ref officialIterations);/* 原版 Boolean 規則固定使用（減法的距離與法線規則同原版） */FieldGraph value = official?FieldGraphComposer.OfficialBoolean(destination.Value,destination2.Value,csgOperation,destination4,destination5):FieldGraphComposer.Boolean(destination.Value,destination2.Value,csgOperation,destination4,destination5);
			if (OfficialPatchGuard.ComputeOptional(OfficialParameterOwnership.Boolean, () => OfficialBooleanPatches.Combine(destination.Value, destination2.Value, csgOperation, destination4, destination5, official, officialIterations)) is { } officialPatch) value = value.WithOfficialPatch(officialPatch);
			da.SetData(0, new FieldGoo(value));
		}
		catch (Exception ex)
		{
			da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<FieldGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
