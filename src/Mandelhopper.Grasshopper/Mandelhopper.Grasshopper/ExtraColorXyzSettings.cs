using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorXyzSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	public override Guid ComponentGuid => new Guid("9afc2146-a5f5-4ca8-8d5f-f501618e7827");

	public ExtraColorXyzSettings()
		: base("Extra Color XYZ Bias", "Extra XYZ", "Official final-orbit XYZ bias source.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Enable bias from the final escape-orbit XYZ. Escape values may change sharply between adjacent surface points.", GH_ParamAccess.item, @default: false);
		p.AddVectorParameter("Axis Weights", "W", "XYZ weights; official default (1,1,1). Use small values to reduce dense palette repetition.", GH_ParamAccess.item, new Vector3d(1.0, 1.0, 1.0));
		p.AddBooleanParameter("Signed", "S", "Use signed coordinates. False follows the official default and uses absolute values; signed sums can cancel to a nearly uniform value.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Divide 1e13", "D", "Divide XYZ by 1e13 before weighting; intended for enormous escape coordinates.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Square X", "X2", "Square weighted X, increasing its range and palette repetition.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Square Y", "Y2", "Square weighted Y, increasing its range and palette repetition.", GH_ParamAccess.item, @default: false);
		p.AddBooleanParameter("Square Z", "Z2", "Square weighted Z, increasing its range and palette repetition.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Iteration Scale", "IS", "Multiply XYZ contribution by 1 + scale × final iteration; default 0.", GH_ParamAccess.item, 0.0);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new ExtraColorXyzParameter(), "XYZ Bias", "XYZ", "Connect to Extra Coloring Assembly.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		bool destination2 = false;
		bool destination3 = false;
		bool destination4 = false;
		bool destination5 = false;
		bool destination6 = false;
		double destination7 = 0.0;
		Vector3d destination8 = new Vector3d(1.0, 1.0, 1.0);
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination8) || !da.GetData(2, ref destination2) || !da.GetData(3, ref destination3) || !da.GetData(4, ref destination4) || !da.GetData(5, ref destination5) || !da.GetData(6, ref destination6) || !da.GetData(7, ref destination7))
		{
			return;
		}
		ExtraColorXyzControls extraColorXyzControls = new ExtraColorXyzControls(destination, new Vector4d(destination8.X, destination8.Y, destination8.Z), destination2, destination3, destination4, destination5, destination6, destination7);
		try
		{
			extraColorXyzControls.Validate();
			da.SetData(0, new ExtraColorXyzGoo(extraColorXyzControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
