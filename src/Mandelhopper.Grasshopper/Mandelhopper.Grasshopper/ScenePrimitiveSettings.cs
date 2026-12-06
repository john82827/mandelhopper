using System;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class ScenePrimitiveSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quinary;
	private static readonly (string Name, int Value)[] Shapes = new(string, int)[11]
	{
		("Plane", 1),
        ("Water",2),
		("Sphere", 3),
		("Box", 4),
		("Rectangle", 5),
		("Circle", 6),
		("Cone", 7),
		("Cylinder", 8),
		("Torus", 9),
		("Prism", 10),
		("Ellipsoid", 11)
	};

	public override Guid ComponentGuid => new Guid("494252ac-9e91-417e-8e9a-01caa74dc297");

	public ScenePrimitiveSettings()
		: base("Primitive Field", "Primitive", "Create a standalone Mandelbulber analytic primitive Field. Combine it with any other Field using Boolean Field.", "Mandelhopper", global::Mandelhopper.Orbit.Grasshopper.RibbonCategories.Field)
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddIntegerParameter("Shape", "S", "Official object type; connect a Value List.", GH_ParamAccess.item, 3);
		p.AddPointParameter("Position", "P", "Primitive origin.", GH_ParamAccess.item, Point3d.Origin);
		p.AddVectorParameter("Rotation", "R", "Rotation in degrees.", GH_ParamAccess.item, Vector3d.Zero);
		p.AddVectorParameter("Repeat", "RP", "Per-axis repeat periods; zero disables repetition.", GH_ParamAccess.item, Vector3d.Zero);
		p.AddVectorParameter("Size / Radius", "SZ", "Shape dimensions: Sphere/Circle radius X; Box/Rectangle full XYZ/XY extents; Cone/Cylinder radius X and full height Y; Torus major radius X; Prism full depth Y; Ellipsoid XYZ semiaxes. Unconnected defaults follow the selected shape.", GH_ParamAccess.item);
		p[4].Optional = true;
		p.AddBooleanParameter("Empty", "EM", "Official hollow-shell mode.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Wall Thickness", "WT", "Official wall thickness.", GH_ParamAccess.item, 0.0);
		p.AddNumberParameter("Rounding", "RD", "Official Box rounding.", GH_ParamAccess.item, 1E-15);
		p.AddBooleanParameter("Limits Enabled", "LE", "Enable local clipping bounds.", GH_ParamAccess.item, @default: false);
		p.AddVectorParameter("Limits Max", "LMAX", "Local clipping maximum.", GH_ParamAccess.item, new Vector3d(0.7, 0.7, 0.7));
		p.AddVectorParameter("Limits Min", "LMIN", "Local clipping minimum.", GH_ParamAccess.item, new Vector3d(-0.7, -0.7, -0.7));
		p.AddBooleanParameter("Iteration Fog Mask", "IFM", "Use this primitive volume to bound Iteration Fog.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Caps", "CC", "Cone and Cylinder only; ignored by other shapes.", GH_ParamAccess.item, @default: true);
		p.AddNumberParameter("Tube Radius", "TR", "Torus only; official tube radius.", GH_ParamAccess.item, 0.2);
		p.AddNumberParameter("Ring L-Pow", "RLP", "Torus only; ring distance exponent is 2 raised to this value.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Tube L-Pow", "TLP", "Torus only; tube distance exponent is 2 raised to this value.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Prism Angle", "PA", "Prism only; official angle in degrees (0 to 180).", GH_ParamAccess.item, 60.0);
		p.AddNumberParameter("Triangle Height", "TH", "Prism only; official triangle-height parameter.", GH_ParamAccess.item, 1.0);
        p.AddBooleanParameter("Official Surface Color","OC","Use material base color on primitive hits instead of fractal palette; Boolean composition retains orbit metadata for fog. False preserves legacy native behavior.",GH_ParamAccess.item,false);
        p.AddIntegerParameter("Material ID","MI","Object material ID. Use Scene Materials to define IDs; default1 preserves the single-material path.",GH_ParamAccess.item,1);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new FieldParameter(), "Field", "F", "Independent analytic primitive Field.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		int destination = 3;int materialId=1;bool officialSurface=false;
		Point3d destination2 = Point3d.Origin;
		Vector3d destination3 = Vector3d.Zero;
		Vector3d destination4 = Vector3d.Zero;
		Vector3d vector3d = new Vector3d(1.0, 1.0, 1.0);
		Vector3d destination5 = new Vector3d(0.7, 0.7, 0.7);
		Vector3d destination6 = new Vector3d(-0.7, -0.7, -0.7);
		bool destination7 = false;
		bool destination8 = false;
		bool destination9 = false;
		bool destination10 = true;
		double destination11 = 0.0;
		double destination12 = 1E-15;
		double destination13 = 0.2;
		double destination14 = 1.0;
		double destination15 = 1.0;
		double destination16 = 60.0;
		double destination17 = 1.0;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3) || !da.GetData(3, ref destination4) || !da.GetData(5, ref destination7) || !da.GetData(6, ref destination11) || !da.GetData(7, ref destination12) || !da.GetData(8, ref destination8) || !da.GetData(9, ref destination5) || !da.GetData(10, ref destination6) || !da.GetData(11, ref destination9) || !da.GetData(12, ref destination10) || !da.GetData(13, ref destination13) || !da.GetData(14, ref destination14) || !da.GetData(15, ref destination15) || !da.GetData(16, ref destination16) || !da.GetData(17, ref destination17)||!da.GetData(18,ref officialSurface)||!da.GetData(19,ref materialId))
		{
			return;
		}
		vector3d = ((destination == 11) ? new Vector3d(1.0, 0.5, 0.5) : new Vector3d(1.0, 1.0, 1.0));
		da.GetData(4, ref vector3d);
		try
		{
			EnumValueListBinder.Populate(base.Params.Input[0], Shapes);
			if (!Enum.IsDefined((PrimitiveKind)destination))
			{
				throw new ArgumentException("Shape must use one of the provided official Value List values.");
			}
			ScenePrimitive obj = new ScenePrimitive
			{
				Enabled = true,OfficialSurfaceColoring=officialSurface,MaterialId=materialId,
				Kind = (PrimitiveKind)destination,
				Center = new Vector4d(destination2.X, destination2.Y, destination2.Z),
				RotationDegrees = new Vector4d(destination3.X, destination3.Y, destination3.Z),
				Repeat = new Vector4d(destination4.X, destination4.Y, destination4.Z),
				Dimensions = new Vector4d(vector3d.X, vector3d.Y, vector3d.Z),
				Empty = destination7,
				WallThickness = destination11,
				Rounding = destination12,
				LimitsEnabled = (destination8 && destination != 10),
				LimitsMax = new Vector4d(destination5.X, destination5.Y, destination5.Z),
				LimitsMin = new Vector4d(destination6.X, destination6.Y, destination6.Z),
				CylinderCaps = destination10,
				TorusTubeRadius = destination13,
				TorusRadiusLPow = destination14,
				TorusTubeRadiusLPow = destination15,
				PrismAngleDegrees = destination16,
				PrismTriangleHeight = destination17,
				IterationFogMask = destination9
			};
			obj.Validate();
			PrimitiveFieldNode primitiveFieldNode = new PrimitiveFieldNode(obj);
			IReadOnlyList<PrimitiveFieldNode> iterationFogMasks;
			if (!destination9)
			{
				IReadOnlyList<PrimitiveFieldNode> readOnlyList = Array.Empty<PrimitiveFieldNode>();
				iterationFogMasks = readOnlyList;
			}
			else
			{
				IReadOnlyList<PrimitiveFieldNode> readOnlyList = new _003C_003Ez__ReadOnlySingleElementList<PrimitiveFieldNode>(primitiveFieldNode);
				iterationFogMasks = readOnlyList;
			}
			FieldGraph fieldGraph = new FieldGraph(primitiveFieldNode, iterationFogMasks);
			fieldGraph.Validate();
			fieldGraph = fieldGraph.WithOfficialPatch(OfficialPatchGuard.Compute(OfficialParameterOwnership.ScenePrimitive, () => OfficialPrimitivePatches.Base(fieldGraph)));
			da.SetData(0, new FieldGoo(fieldGraph));
		}
		catch (Exception ex)
		{
			da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<FieldGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
